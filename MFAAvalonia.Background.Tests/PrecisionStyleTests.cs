using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Xunit;

namespace MFAAvalonia.Background.Tests;

public class PrecisionStyleTests
{
    private sealed class ToolPage : UserControl { }

    [AvaloniaTheory]
    [InlineData(true, "#18181B", "#FAFAFA", "#FFFFFF", "#B91C1C")]
    [InlineData(false, "#F4F4F5", "#09090B", "#151519", "#FCA5A5")]
    public async Task ToolStylesResolveInBothThemes(
        bool light, string primary, string onPrimary, string surface, string error)
    {
        var root = new Uri("avares://MFAAvalonia.Background.Tests/");
        var page = new ToolPage();
        page.Classes.Add("precision-page");
        var action = new Button { Content = "识别" };
        action.Classes.Add("pill");
        action.Classes.Add("active");
        var text = new TextBlock { Text = "读取失败" };
        var status = new Border { Child = text };
        status.Classes.Add("precision-status");
        status.Classes.Add("error");
        var card = new Border { Child = new StackPanel { Children = { action, status } } };
        card.Classes.Add("card");
        page.Content = card;
        var window = new Window
        {
            Width = 720,
            Height = 450,
            Content = page,
            RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark,
        };
        window.Resources.MergedDictionaries.Add(new ResourceInclude(root)
        {
            Source = new Uri(root, light ? "PrecisionLight.axaml" : "PrecisionDark.axaml"),
        });
        window.Styles.Add(new StyleInclude(root) { Source = new Uri(root, "PrecisionComponents.axaml") });
        window.Show();
        try
        {
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(300);
            Assert.Equal(Color.Parse(surface), Assert.IsAssignableFrom<ISolidColorBrush>(card.Background).Color);
            Assert.Equal(new CornerRadius(14), card.CornerRadius);
            Assert.Equal(Color.Parse(primary), Assert.IsAssignableFrom<ISolidColorBrush>(action.Background).Color);
            Assert.Equal(Color.Parse(onPrimary), Assert.IsAssignableFrom<ISolidColorBrush>(action.Foreground).Color);
            Assert.Equal(Color.Parse(error), Assert.IsAssignableFrom<ISolidColorBrush>(text.Foreground).Color);
        }
        finally
        {
            window.Close();
        }
    }
}
