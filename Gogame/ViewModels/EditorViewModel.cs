using Avalonia.Controls;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gogame.Migrations;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using static Gogame.Models.GoGame;
using static Gogame.Models.GoGame.GoBoard;

namespace Gogame.ViewModels
{
    public enum MarkerType { 
        None, 
        Triangle, 
        Square, 
        Circle, 
        Cross 
    }

    public class BoardMarker
    {
        public int X { get; set; }
        public int Y { get; set; }
        public MarkerType Type { get; set; }
        public BoardMarker(int x, int y, MarkerType type)
        {
            X = x;
            Y = y;
            Type = type;
        }
    }
    public partial class EditorViewModel : ViewModelBase
    {
        public GoBoard Board { get; set; }
        public List<MoveRecord> MoveHistory { get; } = new();
        public List<BoardMarker> Markers { get; } = new();

        [ObservableProperty]
        private int _currentMoveIndex = 0;

        [ObservableProperty]
        private Stone _currentPlacingColor = Stone.Black;

        [ObservableProperty]
        private bool _isEditMode = false;

        [ObservableProperty]
        private MarkerType _selectedMarker = MarkerType.None;

        [ObservableProperty]
        private int _blackCaptures = 0;

        [ObservableProperty]
        private int _whiteCaptures = 0;

        public IBrush BlackTextColor => CurrentPlacingColor == Stone.Black ? Brushes.White : new SolidColorBrush(Color.Parse("#8B94A0"));
        public IBrush WhiteTextColor => CurrentPlacingColor == Stone.White ? Brushes.White : new SolidColorBrush(Color.Parse("#8B94A0"));

        public event Action? BoardChanged;
        public EditorViewModel()
        {
            Board = new GoBoard(19);
        }

        partial void OnCurrentPlacingColorChanged(Stone value)
        {
            OnPropertyChanged(nameof(BlackTextColor));
            OnPropertyChanged(nameof(WhiteTextColor));
        }

        // Clearing the board into the default state
        [RelayCommand]
        public void NewGame()
        {
            Board = new GoBoard(Board.Size);
            MoveHistory.Clear();
            Markers.Clear();
            CurrentMoveIndex = 0;
            CurrentPlacingColor = Stone.Black;
            UpdateCaptures();
            BoardChanged?.Invoke();
        }

        // Size change of the board
        [RelayCommand]
        private void SetSize9() => ChangeSize(9);

        [RelayCommand]
        private void SetSize13() => ChangeSize(13);

        [RelayCommand]
        private void SetSize19() => ChangeSize(19);
        private void ChangeSize(int size)
        {
            if (Board.Size == size) return;
            Board = new GoBoard(size);
            MoveHistory.Clear();
            Markers.Clear();
            CurrentMoveIndex = 0;
            CurrentPlacingColor = Stone.Black;
            UpdateCaptures();
            BoardChanged?.Invoke();
        }

        // Marker selection
        [RelayCommand]
        private void SelectMarker(MarkerType type)
        {
            SelectedMarker = (SelectedMarker == type) ? MarkerType.None : type;
        }

        // Clear all markers
        [RelayCommand]
        private void ClearMarkers()
        {
            Markers.Clear();
            BoardChanged?.Invoke();
        }

        // Place stone
        public void PlaceStone(int x, int y)
        {
            // Cut future moves
            if (CurrentMoveIndex < MoveHistory.Count)
            {
                MoveHistory.RemoveRange(CurrentMoveIndex, MoveHistory.Count - CurrentMoveIndex);
            }

            bool placed = Board.PlaceStone(x, y, CurrentPlacingColor);

            if (placed)
            {
                Board.SwitchTurnAfterMove();
                var move = new MoveRecord(CurrentPlacingColor, x, y, false);
                MoveHistory.Add(move);
                CurrentMoveIndex++;

                CurrentPlacingColor = Board.CurrentPlayer;
                UpdateCaptures();
                BoardChanged?.Invoke();
            }
        }

        // Marker placement
        public void PlaceMarker(int x, int y)
        {
            if (SelectedMarker == MarkerType.None) return;

            // Remove marker if it's already at this position
            Markers.RemoveAll(m => m.X == x && m.Y == y);

            Markers.Add(new BoardMarker(x, y, SelectedMarker));
            BoardChanged?.Invoke();
        }

        // Stone toggle for edit mode
        public void ToggleSetupStone(int x, int y)
        {
            if(!Board.IsOnBoard(x, y)) return;

            if (Board.Board[x, y] == Stone.Empty)
            {
                Board.Board[x, y] = Stone.Black;
            }else if (Board.Board[x, y] == Stone.Black)
            {
                Board.Board[x, y] = Stone.White;
            }
            else
            {
                Board.Board[x, y] = Stone.Empty;
            }

            BoardChanged?.Invoke();
        }


        // Next move
        [RelayCommand]
        private void StepForward()
        {
            if(CurrentMoveIndex < MoveHistory.Count)
            {
                CurrentMoveIndex++;
                ReplayMoves();
            }
        }

        // Previous move
        [RelayCommand]
        private void StepBack()
        {
            if(CurrentMoveIndex > 0)
            {
                CurrentMoveIndex--;
                ReplayMoves();
            }
        }

        // The beggining of the game
        [RelayCommand]
        private void GoToStart()
        {
            CurrentMoveIndex = 0;
            ReplayMoves();
        }

        // The game end of the game
        [RelayCommand]
        private void GoToEnd()
        {
            CurrentMoveIndex = MoveHistory.Count;
            ReplayMoves();
        }

        // Pass
        [RelayCommand]
        private void Pass()
        {
            // Cut future moves
            if(CurrentMoveIndex < MoveHistory.Count)
            {
                MoveHistory.RemoveRange(CurrentMoveIndex, MoveHistory.Count - CurrentMoveIndex);
            }

            var move = new MoveRecord(CurrentPlacingColor, -1, -1, true);
            MoveHistory.Add(move);
            CurrentMoveIndex++;

            CurrentPlacingColor = CurrentPlacingColor == Stone.Black ? Stone.White : Stone.Black;
            Board.Pass(move.Color);
            UpdateCaptures();
            BoardChanged?.Invoke();
        }

        // Reload of the board
        private void ReplayMoves()
        {
            Board.Reset();
            CurrentPlacingColor = Stone.Black;

            for(int i = 0; i < CurrentMoveIndex; i++)
            {
                var move = MoveHistory[i];
                if (move.IsPass)
                {
                    Board.Pass(move.Color);
                }
                else
                {
                    Board.PlaceStone(move.X, move.Y, move.Color);
                    Board.SwitchTurnAfterMove();
                }
            }

            CurrentPlacingColor = Board.CurrentPlayer;
            UpdateCaptures();
            BoardChanged?.Invoke();
        }

        // Stone captures
        private void UpdateCaptures()
        {
            BlackCaptures = Board.BlackCaptures;
            WhiteCaptures = Board.WhiteCaptures;
        }
    }
}
