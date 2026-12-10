using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MFAAvalonia.Views.Pages;
using Xunit;

namespace MFAAvalonia.Background.Tests;

public class GachaBatchDialogTests
{
    [AvaloniaFact]
    public async Task PermanentDeleteRequiresSecondControlAndUsesLatestSelectedPreview()
    {
        var first = new GachaBatchSummary("first", 1000, 1);
        var second = new GachaBatchSummary("second", 2000, 1);
        var lateDetails = new TaskCompletionSource<GachaBatchDetails>();
        var visibleRecord = new GachaBatchRecord("席宁", "混沌都市", "2026-12-08 20:00:00", "狂", "常驻");
        GachaBatchSummary? removed = null;
        var dialog = new GachaBatchDialog("新角色", [first, second],
            batch => batch == first ? lateDetails.Task : Task.FromResult(new GachaBatchDetails([visibleRecord], "second-revision")),
            (batch, revision, permanent) =>
            {
                Assert.True(permanent);
                Assert.Equal("second-revision", revision);
                removed = batch;
                return Task.FromResult(new GachaBatchRemoval(1, null));
            });
        var owner = new Window();
        owner.Show();
        try
        {
            var completion = dialog.ShowDialog<GachaBatchRemoval>(owner);
            var batches = dialog.FindControl<ListBox>("BatchList")!;
            var rows = dialog.FindControl<ListBox>("RecordList")!;
            var permanent = dialog.FindControl<Button>("PermanentButton")!;
            var confirm = dialog.FindControl<Button>("ConfirmPermanentButton")!;

            batches.SelectedIndex = 0;
            Assert.False(permanent.IsEnabled);
            batches.SelectedIndex = 1;
            lateDetails.SetResult(new GachaBatchDetails([visibleRecord with { Name = "旧结果" }], "first-revision"));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(visibleRecord, Assert.Single(rows.Items));

            permanent.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            permanent.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Null(removed);
            Assert.True(confirm.IsVisible);
            confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(1, (await completion).Count);
            Assert.Equal(second, removed);
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }
}
