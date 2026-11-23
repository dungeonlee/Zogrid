using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WorkstationStudio
{
    // ===== 关于窗：小巧、居中排版、纯文字版权页 =====
    public class AboutWindow : Window
    {
        private static readonly Color Pink = Color.FromRgb(0xFF, 0x2D, 0x9B);
        private static readonly Color PinkDim = Color.FromRgb(0x7A, 0x1F, 0x52);

        public AboutWindow(Window owner)
        {
            if (owner != null) this.Owner = owner;

            StackPanel body;
            var card = PanelUi.CardWindow(this, "关于", out body);
            this.Content = card;
            this.Width = 412;
            this.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            this.Title = "关于 " + AppInfo.FullName;

            // 软件名 + 版本：名字白色加粗，版本粉色，横排居中
            var head = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 6, 0, 4)
            };
            head.Children.Add(new TextBlock
            {
                Text = AppInfo.Name, FontSize = 23, FontWeight = FontWeights.Bold,
                Foreground = PanelUi.B(PanelUi.Text), VerticalAlignment = VerticalAlignment.Bottom
            });
            head.Children.Add(new TextBlock
            {
                Text = AppInfo.Version, FontSize = 15, FontWeight = FontWeights.SemiBold,
                Foreground = PanelUi.B(Pink), Margin = new Thickness(8, 0, 0, 4),
                VerticalAlignment = VerticalAlignment.Bottom
            });
            body.Children.Add(head);

            body.Children.Add(new TextBlock
            {
                Text = AppInfo.EnName + " · " + AppInfo.Tagline,
                FontSize = 11, Foreground = PanelUi.B(PanelUi.Sub),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 12)
            });

            // 分隔线
            body.Children.Add(new Rectangle
            {
                Height = 1, Fill = PanelUi.B(PanelUi.Line),
                Margin = new Thickness(2, 0, 2, 13), Opacity = 0.9
            });

            body.Children.Add(Line("Copyright © " + AppInfo.CopyrightYear + " " + AppInfo.Author + ". 保留所有权利。",
                PanelUi.Text, 12.5, new Thickness(0, 0, 0, 10)));

            body.Children.Add(Line("本软件为闭源免费软件：可免费使用，源代码不公开。", PanelUi.Sub, 11.5, new Thickness(0, 0, 0, 5)));
            body.Children.Add(Line("可免费用于日常办公与商业环境，包括商业演示。", PanelUi.Sub, 11.5, new Thickness(0, 0, 0, 5)));
            body.Children.Add(Line("可免费原样分发，但不得收费，也不得把本软件当商品出售。", PanelUi.Sub, 11.5, new Thickness(0, 0, 0, 5)));
            body.Children.Add(Line("不得修改、反编译或反向工程，也不得再分发修改版。", PanelUi.Sub, 11.5, new Thickness(0, 0, 0, 5)));
            body.Children.Add(Line("按「现状」提供，不附带任何担保；使用造成的损失作者不承担责任。", PanelUi.Sub, 11.5, new Thickness(0, 0, 0, 14)));

            // 底部小徽标 + 关闭
            var pill = new Border
            {
                Background = PanelUi.B(Color.FromRgb(0x2A, 0x1C, 0x26)),
                BorderBrush = PanelUi.B(PinkDim), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 3, 9, 3),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 12)
            };
            pill.Child = new TextBlock
            {
                Text = "闭源 · 免费 · 不收集任何数据",
                FontSize = 10.5, Foreground = PanelUi.B(Color.FromRgb(0xFF, 0xB3, 0xD9))
            };
            body.Children.Add(pill);

            var close = new Button
            {
                Content = "关闭", Height = 28, FontSize = 12, Cursor = Cursors.Hand,
                Background = PanelUi.B(Color.FromRgb(58, 71, 86)),
                Foreground = PanelUi.B(PanelUi.Text),
                BorderBrush = PanelUi.B(PanelUi.Line), BorderThickness = new Thickness(1)
            };
            close.Style = PanelUi.FlatButton();
            close.Click += (s, e) => this.Close();
            body.Children.Add(close);

            this.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { e.Handled = true; this.Close(); }
            };
        }

        private static TextBlock Line(string text, Color color, double size, Thickness margin)
        {
            return new TextBlock
            {
                Text = text, FontSize = size, Foreground = PanelUi.B(color),
                TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center, Margin = margin
            };
        }
    }
}
