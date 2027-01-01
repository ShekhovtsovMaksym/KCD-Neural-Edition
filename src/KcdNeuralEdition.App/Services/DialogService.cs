using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace KcdNeuralEdition.App.Services;

/// <summary>Small localized choice dialog with stable automation ids (used instead of MessageBox where the button
/// set must be explicit, e.g. Install FSR Only / Import Neural Model / Cancel).</summary>
public static class DialogService
{
    /// <summary>Shows a modal choice dialog. Returns the selected option id, or null when dismissed.</summary>
    public static string? Choose(string title, string message, params (string Id, string Label, bool Primary)[] options)
    {
        if (options.Length == 0)
        {
            return null;
        }
        var owner = Application.Current?.MainWindow;
        var window = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = owner is not null && owner.IsVisible ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            MinWidth = 460,
            MaxWidth = 680,
            Owner = owner is not null && owner.IsVisible ? owner : null,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
            UseLayoutRounding = true,
        };
        window.SetResourceReference(Window.BackgroundProperty, "PanelBrush");
        window.SetResourceReference(Window.ForegroundProperty, "TextBrush");

        var root = new Border { Padding = new Thickness(24, 20, 24, 18) };
        var stack = new StackPanel();
        root.Child = stack;

        var heading = new TextBlock
        {
            Text = title,
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 10),
            TextWrapping = TextWrapping.Wrap,
        };
        heading.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        AutomationProperties.SetAutomationId(heading, "DialogTitle");
        stack.Children.Add(heading);

        var body = new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 20,
            Margin = new Thickness(0, 0, 0, 20),
            MaxWidth = 600,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        body.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        AutomationProperties.SetAutomationId(body, "DialogMessage");
        stack.Children.Add(body);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var result = -1;
        for (var i = 0; i < options.Length; i++)
        {
            var index = i;
            var option = options[i];
            var button = new Button
            {
                Content = option.Label,
                MinWidth = 116,
                Margin = new Thickness(8, 0, 0, 0),
                IsDefault = option.Primary,
                IsCancel = !option.Primary && i == options.Length - 1,
            };
            button.SetResourceReference(FrameworkElement.StyleProperty, option.Primary ? "PrimaryButton" : "SecondaryButton");
            AutomationProperties.SetAutomationId(button, option.Id);
            AutomationProperties.SetName(button, option.Label);
            button.Click += (_, _) =>
            {
                result = index;
                window.DialogResult = true;
            };
            buttons.Children.Add(button);
        }
        stack.Children.Add(buttons);
        window.Content = root;
        window.ShowDialog();
        return result >= 0 ? options[result].Id : null;
    }

    /// <summary>Shows a modal single-line text prompt (used for user profile names). Returns null when cancelled.</summary>
    public static string? Prompt(string title, string message, string initialValue, string okLabel, string cancelLabel)
    {
        var owner = Application.Current?.MainWindow;
        var window = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = owner is not null && owner.IsVisible ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            MinWidth = 460,
            MaxWidth = 680,
            Owner = owner is not null && owner.IsVisible ? owner : null,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
        };
        window.SetResourceReference(Window.BackgroundProperty, "PanelBrush");
        window.SetResourceReference(Window.ForegroundProperty, "TextBrush");
        var stack = new StackPanel { Margin = new Thickness(24, 20, 24, 18) };
        var box = new TextBox { Text = initialValue, Margin = new Thickness(0, 0, 0, 16), MinWidth = 400 };
        AutomationProperties.SetAutomationId(box, "PromptInput");
        var heading = new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
        var body = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12), MaxWidth = 600 };
        stack.Children.Add(heading);
        stack.Children.Add(body);
        stack.Children.Add(box);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var ok = new Button { Content = okLabel, MinWidth = 100, IsDefault = true, Margin = new Thickness(8, 0, 0, 0) };
        ok.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryButton");
        AutomationProperties.SetAutomationId(ok, "PromptOk");
        var cancel = new Button { Content = cancelLabel, MinWidth = 100, IsCancel = true };
        cancel.SetResourceReference(FrameworkElement.StyleProperty, "SecondaryButton");
        AutomationProperties.SetAutomationId(cancel, "PromptCancel");
        string? result = null;
        ok.Click += (_, _) =>
        {
            result = box.Text.Trim();
            window.DialogResult = true;
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        stack.Children.Add(buttons);
        window.Content = stack;
        window.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        window.ShowDialog();
        return result;
    }
}
