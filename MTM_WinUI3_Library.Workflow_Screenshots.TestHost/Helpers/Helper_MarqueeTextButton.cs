using System.Runtime.CompilerServices;
using CommunityToolkit.Labs.WinUI.MarqueeTextRns;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media.Animation;

namespace MTM_WinUI3_Library.Workflow_Screenshots.TestHost.Helpers;

public static class Helper_MarqueeTextButton
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text",
        typeof(string),
        typeof(Helper_MarqueeTextButton),
        new PropertyMetadata(string.Empty, OnTextChanged));

    private static readonly ConditionalWeakTable<Button, ButtonState> States = new();

    public static string GetText(DependencyObject element) => (string)element.GetValue(TextProperty);

    public static void SetText(DependencyObject element, string value) => element.SetValue(TextProperty, value);

    private static void OnTextChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e)
    {
        if (dependencyObject is not Button button)
        {
            return;
        }

        var text = e.NewValue as string ?? string.Empty;
        if (!States.TryGetValue(button, out var state))
        {
            state = CreateState(button);
            States.Add(button, state);
            button.Content = state.Root;
        }

        state.TruncatedText.Text = text;
        state.Marquee.Text = text;
        if (state.IsHovered)
        {
            state.Marquee.StopMarquee();
            state.Marquee.StartMarquee();
        }
    }

    private static ButtonState CreateState(Button button)
    {
        var truncatedText = new TextBlock
        {
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        };

        var marquee = new MarqueeText
        {
            Behavior = MarqueeBehavior.Looping,
            Direction = MarqueeDirection.Left,
            RepeatBehavior = RepeatBehavior.Forever,
            Speed = 48,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0,
            IsHitTestVisible = false,
        };

        BindToButton(button, truncatedText, TextBlock.ForegroundProperty, "Foreground");
        BindToButton(button, truncatedText, TextBlock.FontFamilyProperty, "FontFamily");
        BindToButton(button, truncatedText, TextBlock.FontSizeProperty, "FontSize");
        BindToButton(button, truncatedText, TextBlock.FontStyleProperty, "FontStyle");
        BindToButton(button, truncatedText, TextBlock.FontWeightProperty, "FontWeight");
        BindToButton(button, marquee, Control.ForegroundProperty, "Foreground");
        BindToButton(button, marquee, Control.FontFamilyProperty, "FontFamily");
        BindToButton(button, marquee, Control.FontSizeProperty, "FontSize");
        BindToButton(button, marquee, Control.FontStyleProperty, "FontStyle");
        BindToButton(button, marquee, Control.FontWeightProperty, "FontWeight");

        var root = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        root.Children.Add(truncatedText);
        root.Children.Add(marquee);

        var state = new ButtonState(root, truncatedText, marquee);
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.PointerEntered += (_, _) =>
        {
            state.IsHovered = true;
            marquee.Opacity = 1;
            truncatedText.Opacity = 0;
            marquee.StartMarquee();
        };
        button.PointerExited += (_, _) => state.StopHover();
        button.PointerCanceled += (_, _) => state.StopHover();

        return state;
    }

    private static void BindToButton(Button button, DependencyObject target, DependencyProperty property, string path)
    {
        var binding = new Binding
        {
            Source = button,
            Path = new PropertyPath(path),
        };

        switch (target)
        {
            case TextBlock textBlock:
                textBlock.SetBinding(property, binding);
                break;
            case Control control:
                control.SetBinding(property, binding);
                break;
        }
    }

    private sealed class ButtonState(Grid root, TextBlock truncatedText, MarqueeText marquee)
    {
        public Grid Root { get; } = root;

        public TextBlock TruncatedText { get; } = truncatedText;

        public MarqueeText Marquee { get; } = marquee;

        public bool IsHovered { get; set; }

        public void StopHover()
        {
            IsHovered = false;
            Marquee.StopMarquee();
            Marquee.Opacity = 0;
            TruncatedText.Opacity = 1;
        }
    }
}
