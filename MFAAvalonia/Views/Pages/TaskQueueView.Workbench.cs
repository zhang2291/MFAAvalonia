using System;
using System.Diagnostics;
using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace MFAAvalonia.Views.Pages;

public partial class TaskQueueView
{
    private static string WorkbenchExecutable => Path.Combine(AppContext.BaseDirectory,"tools","workbench","MBCCtools.Recorder.exe");
    public static bool HasRecordingWorkbench => OperatingSystem.IsWindows() && File.Exists(WorkbenchExecutable)
        && File.Exists(Path.Combine(AppContext.BaseDirectory,"interface.json"));

    private async void OpenPipelineWorkbench(object? sender, RoutedEventArgs e)
    {
        var item = (sender as MenuItem)?.DataContext as MFAAvalonia.Helper.ValueType.DragItemViewModel ?? _lastTaskMenuItem;
        await LaunchWorkbench(item?.InterfaceItem?.Entry,false);
    }

    private async void OpenNewRecordingWorkbench(object? sender, RoutedEventArgs e) => await LaunchWorkbench(null,true);

    private async System.Threading.Tasks.Task LaunchWorkbench(string? entry,bool recordNew)
    {
        if (!OperatingSystem.IsWindows()) return;
        var root = AppContext.BaseDirectory;
        var executable = WorkbenchExecutable;
        var config = Path.Combine(root, "interface.json");
        async System.Threading.Tasks.Task Notify(string text)
        {
            if (TopLevel.GetTopLevel(this) is not Window owner) return;
            var done = new Button { Content = "知道了", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right };
            var panel = new StackPanel{Margin=new Avalonia.Thickness(18),Spacing=12};
            panel.Children.Add(new TextBlock{Text=text,TextWrapping=Avalonia.Media.TextWrapping.Wrap});panel.Children.Add(done);
            var dialog = new Window{Title="Pipeline 工作台",Width=500,Height=190,Content=panel,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            done.Click+=(_,_)=>dialog.Close();await dialog.ShowDialog(owner);
        }
        if (!File.Exists(executable) || !File.Exists(config))
        {
            await Notify("此安装没有可用的工作台或 MBCCtools 资源。请将独立工作台完整解压到程序目录下的 tools/workbench。");
            return;
        }
        try
        {
            var info = new ProcessStartInfo(executable){WorkingDirectory=Path.GetDirectoryName(executable)!,UseShellExecute=false};
            info.ArgumentList.Add("--project");info.ArgumentList.Add(root);
            if(recordNew)info.ArgumentList.Add("--record-new");
            if (!string.IsNullOrWhiteSpace(entry)){info.ArgumentList.Add("--entry");info.ArgumentList.Add(entry);}
            var resourceStamp = Path.Combine(Path.GetTempPath(),"mbcc-workbench-"+Guid.NewGuid().ToString("N")+".done");
            info.ArgumentList.Add("--receipt");info.ArgumentList.Add(resourceStamp);
            using var child = Process.Start(info) ?? throw new InvalidOperationException("未能启动工作台。");
            await child.WaitForExitAsync();
            if (File.Exists(resourceStamp)){
                File.Delete(resourceStamp);
                await Notify("工作台已写回项目。请在任务空闲时重新打开 MBCCtools，再在主页添加或运行任务。");}
        }
        catch (Exception ex) { await Notify("打开工作台失败："+ex.Message); }
    }
}