
using System;
using Avalonia.Interactivity;
using Avalonia.Threading;
using D8_Demo.Models;
using D8_Demo.ViewModels;

namespace D8_Demo.Views.UserControl;

public partial class ReadView : Avalonia.Controls.UserControl
{
    private ContentViewModel? _reader;

    public ReadView()
    {
        InitializeComponent();
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        TrackReader(DataContext as ContentViewModel);
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        TrackReader(null);
        base.OnUnloaded(e);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (IsLoaded) TrackReader(DataContext as ContentViewModel);
    }

    private void TrackReader(ContentViewModel? reader)
    {
        if (ReferenceEquals(_reader, reader)) return;
        if (_reader != null) _reader.CardLocated -= ShowCard;

        _reader = reader;
        if (_reader == null) return;
        _reader.CardLocated += ShowCard;
        if (_reader.LastReadCard is { } card) ShowCard(card);
    }

    private void ShowCard(Card card)
    {
        // 先让表格处理新增记录，再选中并滚动到目标行。
        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(_reader?.LastReadCard, card)) return;
            CardsGrid.SelectedItem = card;
            CardsGrid.ScrollIntoView(card, null);
        }, DispatcherPriority.Loaded);
    }
}
