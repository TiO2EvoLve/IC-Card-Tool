using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace D8_Demo.Models;

public class Card : INotifyPropertyChanged
{
    private string? _ats;

    public string? SN
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            OnPropertyChanged();
        }
    }

    public string? UID16 { get; set; }
    public string? UID16_ { get; set; }
    public string? UID10 { get; set; }
    public string? UID10_ { get; set; }

    /// <summary>读到的 ATS；卡刚放上未稳定时可能先是「非CPU卡」，后续读到会更新。</summary>
    public string? ATS
    {
        get => _ats;
        set
        {
            if (_ats == value) return;
            _ats = value;
            OnPropertyChanged();
        }
    }

    public DateTime Time { get; set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    public Card(string sn, string uid16, string uid16_, string uid10, string uid10_, string ats, DateTime time)
    {
        SN = sn;
        UID16 = uid16;
        UID16_ = uid16_;
        UID10 = uid10;
        UID10_ = uid10_;
        ATS = ats;
        Time = time;
    }

    public Card()
    {
        
    }
}
