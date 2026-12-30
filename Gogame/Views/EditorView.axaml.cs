using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Gogame.Models;
using Gogame.ViewModels;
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
}