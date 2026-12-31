using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Gogame.Models;
using Gogame.ViewModels;
using System;
using System.IO;
using System.Linq;
using static Gogame.Models.GoGame;

namespace Gogame.Views;

public partial class EditorView : UserControl
{
    private EditorViewModel _viewModel;
    public EditorView(ApiClient apiClient)
    {
        InitializeComponent();
        _viewModel = new EditorViewModel(apiClient);
        DataContext = _viewModel;

        BoardControl.BoardPointerPressed += OnBoardPointerPressed;
        BoardControl.BoardPointerMoved += OnBoardPointerMoved;
        BoardControl.BoardPointerLeft += (s, e) => BoardControl.RemoveGhostStone();

        _viewModel.BoardChanged += () =>
        {
            RedrawBoard();
        };

        BoardControl.DrawBoard(_viewModel.Board);
        _ = _viewModel.LoadHistoryAsync();
    }

    private void RedrawBoard()
    {
        if (_viewModel.Board is null) return;

        var markers = _viewModel.Markers?.ToList();
        BoardControl.DrawBoard(_viewModel.Board, markers);
    }

    // Back to menu
    private void OnBackToMenu(object? sender, RoutedEventArgs e)
    {
        Navigator.NavigateTo(new MenuView());
    }

    // Click on the board
    private void OnBoardPointerPressed(object? sender, Point pos)
    {
        if (!BoardControl.TryGetBoardCoordinates(pos, _viewModel.Board, out int x, out int y))
            return;

        if (_viewModel.IsEditMode)
        {
            if(_viewModel.SelectedMarker != MarkerType.None)
            {
                _viewModel.PlaceMarker(x, y);
            }
            else
            {
                _viewModel.ToggleSetupStone(x, y);
            }
        }
        else
        {
            _viewModel.PlaceStone(x, y);
        }
    }

    // Pointer on the board
    private void OnBoardPointerMoved(object? sender, Point pos)
    {
        if(!BoardControl.TryGetBoardCoordinates(pos, _viewModel.Board, out int x, out int y))
        {
            BoardControl.RemoveGhostStone();
            return;
}
        if (_viewModel.Board.Board[x, y] != Stone.Empty)
        {
            BoardControl.RemoveGhostStone();
            return;
        }

        if (!_viewModel.IsEditMode || _viewModel.SelectedMarker == MarkerType.None)
        {
            BoardControl.ShowGhostStone(_viewModel.Board, x, y, _viewModel.CurrentPlacingColor);
        }
        else
        {
            BoardControl.RemoveGhostStone();
        }
    }

    // Sgf import
    private async void OnImportSgfClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var storageProvider = TopLevel.GetTopLevel(this)?.StorageProvider;

            if (storageProvider is null) return;

            var files = await storageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Import SGF file",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("SGF files")
                    {
                        Patterns = new[] { "*.sgf" }
                    },
                    new FilePickerFileType("All files")
                    {
                        Patterns = new[] { "*.*" }
                    }
                }
            });

            if (files.Count == 0) return;

            var file = files[0];

            await using var stream = await file.OpenReadAsync();
            using var reader = new StreamReader(stream);

            string sgfText = await reader.ReadToEndAsync();

            _viewModel.TryLoadSgf(sgfText);
        }
        catch (Exception ex)
        {
            _viewModel.ErrorImportSgfMessage = $"Import failed: {ex.Message}";
        }
    }

    // Overlay for sgf paste
    private void OnShowPasteClick(object? sender, RoutedEventArgs e)
    {
        _viewModel.ErrorMessage = null;
        PasteSgfTextBox.Text = string.Empty;
        PasteOverlay.IsVisible = true;

        PasteSgfTextBox.Focus();
    }

    // Cancel paste
    private void OnCancelPasteClick(object? sender, RoutedEventArgs e)
    {
        _viewModel.ErrorMessage = null;
        PasteOverlay.IsVisible= false;
    }

    // Load pasted sgf string
    private void OnLoadPasteSgfClick(object? sender, RoutedEventArgs e)
    {
        string sgfText = PasteSgfTextBox.Text ?? string.Empty;
        bool success = _viewModel.TryLoadSgf(sgfText);

        if (success)
        {
            PasteOverlay.IsVisible = false;
        }
    }
}