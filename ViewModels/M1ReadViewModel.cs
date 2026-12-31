using System;
using Avalonia.Controls.ApplicationLifetimes;
using CommunityToolkit.Mvvm.Input;
using D8_Demo.Tool;
using MsBox.Avalonia;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using D8_Demo.Views;
using MsBox.Avalonia.Dto;
using MsBox.Avalonia.Models;

namespace D8_Demo.ViewModels;

public partial class M1ReadViewModel : ViewModelBase
{
    public string[] PasswordOptions { get; } =
        ["FFFFFFFFFFFF", "000000000000", "111111111111", "按扇区装载"];
    [ObservableProperty] private int passwordIndex;
    [ObservableProperty] private bool pwdType = true;
    private string[]? _keysA;
    private string[]? _keysB;
    private byte KeyMode => (byte)(PwdType ? 0x00 : 0x04);

    private string[]? GetSectorKeys()
    {
        if (PasswordIndex == PasswordOptions.Length - 1) return PwdType ? _keysA : _keysB;
        if (PasswordIndex < 0) return null;

        var keys = new string[Sectors.Count];
        Array.Fill(keys, PasswordOptions[PasswordIndex]);
        return keys;
    }

    public ObservableCollection<SectorViewModel> Sectors { get; } = new();
    private readonly CardHelper CardHelper;
    private readonly ContentViewModel CVM;
    private readonly LoadM1KeyViewModel _loadKeys;

    [ObservableProperty] private M1BlockEditor editor = new();
    [ObservableProperty] private bool wholeMode;
    [ObservableProperty] private string selectedPosition = "未选择";
    [ObservableProperty] private int selectedSectorIndex = -1;
    [ObservableProperty] private int selectedBlockIndex = -1;

    private ulong _readUid;
    private string[]? _readKeys;
    private bool _readWithKeyA;
    
    public M1ReadViewModel(CardHelper cardHelper, ContentViewModel contentViewModel, LoadM1KeyViewModel loadKeys)
    {
        CardHelper = cardHelper;
        CVM = contentViewModel;
        _loadKeys = loadKeys;
        for (int i = 0; i < 16; i++) Sectors.Add(new SectorViewModel(i, this));
    }
    
    
    public void SelectBlock(int sectorIndex, int blockIndex)
    {
        if (SelectedSectorIndex == sectorIndex && SelectedBlockIndex == blockIndex) return;
        SelectedSectorIndex = sectorIndex;
        SelectedBlockIndex = blockIndex;
        SelectedPosition = $"扇区 {sectorIndex} · 块 {blockIndex}";
    }

    internal async Task EditBlock(BlockCellViewModel block, string? preset)
    {
        if (!block.HasData || App.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop ||
            desktop.MainWindow is not { } owner) return;

        SelectBlock(block.SectorIndex, block.BlockIndex);
        Editor = new M1BlockEditor(block.Data, block.IsTrailer, _readWithKeyA, _readKeys?[block.SectorIndex]);
        Editor.ApplyPreset(preset);
        var dialog = new M1BlockEditorWindow { DataContext = this };
        try
        {
            await dialog.ShowDialog(owner);
        }
        finally
        {
            // 关闭窗口即丢弃草稿，再次编辑从卡片读回值开始。
            Editor = new M1BlockEditor();
        }
    }

    [RelayCommand]
    private Task Read() => M1ReadSector();
    
    private async Task M1ReadSector(string[]? refreshKeys = null)
    {
        var keys = refreshKeys ?? GetSectorKeys();
        if (keys == null)
        {
            await ShowMissingKeys();
            return;
        }

        if (!CardHelper.isConnected)
        {
            await MessageBoxManager.GetMessageBoxStandard("警告", "请先打开端口").ShowAsync();
            return;
        }

        CardHelper.Reset();
        var uid = CardHelper.FindCard();
        if (uid == 0)
        {
            await MessageBoxManager.GetMessageBoxStandard("警告", "寻卡失败").ShowAsync();
            return;
        }
        
        _readUid = uid;
        _readKeys = keys;
        _readWithKeyA = PwdType;
        for (byte i = 0; i < 16; i++)
        {
            var sector = Sectors[i];
            for (byte j = 0; j < 4; j++)
            {
                string blockContent;
                if (CardHelper.AuthenticationPass(KeyMode, (byte)(4 * i + j), keys[i]))
                {
                    var raw = CardHelper.M1ReadSector((byte)(4 * i + j));
                    blockContent = raw.Length >= 32 ? raw.Substring(0, 32) : raw;
                }
                else
                {
                    blockContent = "密码错误";
                }

                sector.SetBlockData(j, blockContent);
            }
        }

    }

    [RelayCommand]
    private async Task Write(M1BlockEditorWindow? owner)
    {
        var editor = Editor;
        if (owner == null || !editor.CanWrite || SelectedSectorIndex < 0 || SelectedBlockIndex < 0) return;
        var address = SelectedSectorIndex * 4 + SelectedBlockIndex;
        var data = editor.WholeText;

        var keys = GetSectorKeys();
        if (keys == null)
        {
            editor.Message = "请关闭编辑窗口，装载对应密码或选择统一密码。";
            return;
        }

        if (editor.IsTrailer)
        {
            var answer = await MessageBoxManager.GetMessageBoxCustom(new MessageBoxCustomParams
            {
                ContentTitle = "确认写入控制块",
                WindowStartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner,
                ContentMessage = $"将覆盖扇区 {SelectedSectorIndex} 的 Key A、控制位、用户字节和 Key B。\n" +
                    "请确认两组密钥均为目标值，切勿把读回的占位零当作密钥。\n控制位或密钥错误可能导致扇区无法再访问。",
                ButtonDefinitions = new[]
                {
                    new ButtonDefinition { Name = "取消", IsDefault = true, IsCancel = true },
                    new ButtonDefinition { Name = "确认写入" }
                }
            }).ShowWindowDialogAsync(owner);
            if (answer != "确认写入" || editor != Editor || data != editor.WholeText) return;
        }

        if (!CardHelper.isConnected)
        {
            editor.Message = "请先打开读卡器端口。";
            return;
        }

        CardHelper.Reset();
        var uid = CardHelper.FindCard();
        if (uid == 0 || uid != _readUid)
        {
            editor.Message = "未找到原卡，请放回原卡再写入。";
            return;
        }

        if (!CardHelper.AuthenticationPass(KeyMode, (byte)address, keys[SelectedSectorIndex]))
        {
            editor.Message = "密码验证失败，请检查当前扇区的密码。";
            CVM.AddLog("密码验证错误");
            return;
        }

        if (CardHelper.M1WriteSector(address, data))
        {
            CVM.AddLog("M1修改成功");
            if (editor.IsTrailer)
            {
                // 只对本次回读使用写入后的密钥，不覆盖用户装载的密码。
                var newKey = PwdType ? data[..12] : data[20..];
                if (keys[SelectedSectorIndex] != newKey)
                {
                    keys = (string[])keys.Clone();
                    keys[SelectedSectorIndex] = newKey;
                    CVM.AddLog($"扇区 {SelectedSectorIndex} 密钥已修改，下次读写请更新密码配置。");
                }
            }
            Sectors[SelectedSectorIndex].SetBlockData(SelectedBlockIndex, "");
            owner.Close();
            await M1ReadSector(keys);
        }
        else
        {
            editor.Message = "写入失败，请检查卡片后重试。";
            CVM.AddLog("M1修改失败");
        }
    }
    
    private Task ShowMissingKeys() => MessageBoxManager.GetMessageBoxStandard("提示",
        $"请先装载 {(PwdType ? "A" : "B")} 密码，或在下拉框选择统一密码。").ShowAsync();

    [RelayCommand]
    private async Task LoadKey()
    {
        if (App.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop ||
            desktop.MainWindow == null) return;

        var view = new LoadM1KeyView(_loadKeys);
        var mode = KeyMode;
        view.Prepare(mode, GetSectorKeys() ?? new string[Sectors.Count]);
        var keys = await view.ShowDialog<string[]?>(desktop.MainWindow);
        if (keys == null) return;

        if (mode == 0) _keysA = keys;
        else _keysB = keys;
        PasswordIndex = PasswordOptions.Length - 1;
    }
    
}
