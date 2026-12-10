using Avalonia.Controls;
using Avalonia.Interactivity;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MFAAvalonia.Views.Pages;

public sealed record GachaBatchSummary(string Id, long StartedAtMs, int Count)
{
    public string TimeText => DateTimeOffset.FromUnixTimeMilliseconds(StartedAtMs).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
    public string CountText => $"新增 {Count} 条";
}

public sealed record GachaBatchRecord(string Name, string Pool, string Time, string Rarity, string TrackingType);
public sealed record GachaBatchDetails(IReadOnlyList<GachaBatchRecord> Records, string Revision);
public sealed record GachaBatchRemoval(int Count, string? BackupPath);

public partial class GachaBatchDialog : Window
{
    private readonly Func<GachaBatchSummary, Task<GachaBatchDetails>> _load;
    private readonly Func<GachaBatchSummary, string, bool, Task<GachaBatchRemoval>> _remove;
    private GachaBatchDetails? _details;
    private int _selection;
    private bool _confirmPermanent;
    private bool _closed;
    private bool _deleting;

    public GachaBatchDialog() : this("", [],
        _ => Task.FromException<GachaBatchDetails>(new InvalidOperationException("尚未选择抽卡档案。")),
        (_, _, _) => Task.FromException<GachaBatchRemoval>(new InvalidOperationException("尚未选择抽卡档案。")))
    {
    }

    public GachaBatchDialog(
        string archiveName, IReadOnlyList<GachaBatchSummary> batches,
        Func<GachaBatchSummary, Task<GachaBatchDetails>> load,
        Func<GachaBatchSummary, string, bool, Task<GachaBatchRemoval>> remove)
    {
        _load = load;
        _remove = remove;
        InitializeComponent();
        ArchiveTitle.Text = archiveName;
        BatchList.ItemsSource = batches;
        EmptyText.IsVisible = batches.Count == 0;
        Closing += (_, args) => args.Cancel = _deleting;
        Closed += (_, _) => _closed = true;
        UpdateActions();
    }

    private void UpdateActions()
    {
        var ready = _details != null && !_deleting;
        BatchList.IsEnabled = !_deleting;
        BackupButton.IsVisible = PermanentButton.IsVisible = !_confirmPermanent;
        BackupButton.IsEnabled = PermanentButton.IsEnabled = ready && !_confirmPermanent;
        ConfirmPermanentButton.IsVisible = _confirmPermanent;
        ConfirmPermanentButton.IsEnabled = ready && _confirmPermanent;
        CloseButton.Content = _confirmPermanent ? "取消永久删除" : "关闭";
        CloseButton.IsEnabled = !_deleting;
    }

    private void ShowMessage(string? text, bool error = false, bool warning = false)
    {
        MessageText.Text = text;
        MessageBanner.IsVisible = !string.IsNullOrEmpty(text);
        MessageBanner.Classes.Set("error", error);
        MessageBanner.Classes.Set("warning", warning);
    }

    private async void OnBatchChanged(object? sender, SelectionChangedEventArgs args)
    {
        var version = ++_selection;
        _details = null;
        _confirmPermanent = false;
        RecordList.ItemsSource = null;
        ColumnHeadings.IsVisible = false;
        ShowMessage(null);
        UpdateActions();
        if (BatchList.SelectedItem is not GachaBatchSummary batch)
        {
            DetailTitle.Text = "选择一个批次查看明细";
            return;
        }
        DetailTitle.Text = "正在加载批次明细…";
        try
        {
            var details = await _load(batch);
            if (_closed || version != _selection) return;
            if (details.Records.Count != batch.Count)
                throw new InvalidOperationException("批次条数已变化，请关闭并重新打开批次管理。");
            _details = details;
            DetailTitle.Text = $"{batch.TimeText} · {batch.CountText}";
            RecordList.ItemsSource = details.Records;
            ColumnHeadings.IsVisible = true;
        }
        catch (Exception error)
        {
            if (_closed || version != _selection) return;
            DetailTitle.Text = "无法读取批次明细";
            ShowMessage(error.Message, error: true);
        }
        UpdateActions();
    }

    private void OnClose(object? sender, RoutedEventArgs args)
    {
        if (!_confirmPermanent)
        {
            Close();
            return;
        }
        _confirmPermanent = false;
        ShowMessage(null);
        UpdateActions();
    }

    private async void OnBackup(object? sender, RoutedEventArgs args)
    {
        if (!_confirmPermanent) await Remove(false);
    }

    private void OnPermanent(object? sender, RoutedEventArgs args)
    {
        if (BatchList.SelectedItem is not GachaBatchSummary batch || _details == null || _deleting || _confirmPermanent) return;
        _confirmPermanent = true;
        ShowMessage($"将永久删除「{ArchiveTitle.Text}」在 {batch.TimeText} 新增的 {batch.Count} 条记录。此操作无法撤销。",
            warning: true);
        UpdateActions();
    }

    private async void OnConfirmPermanent(object? sender, RoutedEventArgs args)
    {
        if (_confirmPermanent) await Remove(true);
    }

    private async Task Remove(bool permanent)
    {
        if (_deleting || _details is not { } details || BatchList.SelectedItem is not GachaBatchSummary batch) return;
        _deleting = true;
        ShowMessage("正在保存变更…");
        UpdateActions();
        try
        {
            var result = await _remove(batch, details.Revision, permanent);
            _deleting = false;
            Close(result);
        }
        catch (Exception error)
        {
            _confirmPermanent = false;
            ShowMessage(error.Message, error: true);
        }
        finally
        {
            _deleting = false;
            if (!_closed) UpdateActions();
        }
    }
}
