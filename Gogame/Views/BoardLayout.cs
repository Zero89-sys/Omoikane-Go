using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using System;
using System.Collections.Generic;
using System.Text;

namespace Gogame.Views
{
    public class BoardLayout : Panel
    {
        private readonly Decorator _main = new();
        private readonly ScrollViewer _side = new()
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        public BoardLayout()
        {
            var grid = new Grid
            {
                Margin = new Avalonia.Thickness(12),
                ColumnDefinitions = new ColumnDefinitions("*, Auto"),
                RowDefinitions = new RowDefinitions("*, Auto"),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetColumn(_side, 1);
            grid.Children.Add(_main);
            grid.Children.Add(_side);
            Children.Add(grid);

            SizeChanged += OnLayoutSizeChanged;
        }

        public Control? Main
        {
            get => _main.Child;
            set => _main.Child = value;
        }

        public Control? Side
        {
            get => _side.Content as Control;
            set => _side.Content = value;
        }

        private void OnLayoutSizeChanged(object? sender, SizeChangedEventArgs e)
        {
            double width = e.NewSize.Width;
            double height = e.NewSize.Height;
            bool narrow = width < 600 || width < height * 1.1;

            Grid.SetColumn(_side, narrow ? 0 : 1);
            Grid.SetRow(_side, narrow ? 1 : 0);
            _side.MaxHeight = narrow ? height * 0.45 : double.PositiveInfinity;
            _side.Margin = narrow ? new Thickness(12) : new Thickness(58, 12, 12, 12);
        }
    }
}
