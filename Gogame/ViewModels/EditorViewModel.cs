using Avalonia.Controls;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gogame.Dto;
using Gogame.Migrations;
using Gogame.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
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
        private readonly ApiClient _apiClient;
        private readonly LocalDbService _localDbService;
        private bool _isLocalHistory = false;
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
        public EditorViewModel(ApiClient apiClient)
        {
            _apiClient = apiClient;
            _localDbService = new LocalDbService();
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
            _setupStones.Clear();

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
            _setupStones.Clear();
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

            foreach(var setupStone in _setupStones)
            {
                if(Board.IsOnBoard(setupStone.X, setupStone.Y))
                {
                    Board.Board[setupStone.X, setupStone.Y] = setupStone.Color;
                }
            }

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

        [ObservableProperty]
        private ObservableCollection<GameHistoryRow> _gameHistory = new();
        [ObservableProperty]
        private GameHistoryRow? _selectedGame;
        [ObservableProperty]
        private int _currentPage = 0;
        [ObservableProperty]
        private int _totalPages = 1;
        [ObservableProperty]
        private string _pageText = "Page 1 / 1";
        [ObservableProperty]
        private bool _canGoNextPage;
        [ObservableProperty]
        private bool _canGoPrevPage;
        [ObservableProperty]
        private string _noHistoryGames;
        [ObservableProperty]
        private bool _hasNoHistory = false;
        [ObservableProperty]
        private string _errorMessage;
        [ObservableProperty]
        private bool _hasError = false;
        private readonly List<SgfSetupStone> _setupStones = new();
        [ObservableProperty]
        private string? _errorImportSgfMessage;
        public bool HasImportSgfError => !string.IsNullOrWhiteSpace(ErrorImportSgfMessage);
        partial void OnErrorImportSgfMessageChanged(string? value)
        {
            OnPropertyChanged(nameof(HasImportSgfError));
        }

        // Current game history page
        partial void OnCurrentPageChanged(int value)
        {
            PageText = $"Page {value + 1} / {TotalPages}";
            CanGoPrevPage = value > 0;
            CanGoNextPage = value < TotalPages - 1;
        }

        // Total amount of pages
        partial void OnTotalPagesChanged(int value)
        {
            PageText = $"Page {CurrentPage + 1} / {value}";
            CanGoNextPage = CurrentPage < value - 1;
        }

        // Game history load
        public async Task LoadHistoryAsync()
        {
            bool isLoggedIn = App.Session?.IsLoggedIn == true;
            _isLocalHistory = !isLoggedIn;

            int skip = CurrentPage * 10;
            int take = 10;

            GameHistoryPage? result = null;
            try
            {
                if (isLoggedIn)
                {
                    var apiResult = await _apiClient.GetGameHistoryAsync(skip, take);
                    if (apiResult.Success)
                    {
                        result = apiResult.Data;
                    }
                    else
                    {
                        ErrorMessage = "Failed to load game history.";
                        HasError = true;
                    }
                }
                else
                {
                    result = await _localDbService.GetLocalGamesAsync(skip, take);
                }

                if(result != null)
                {
                    HasError = false;
                    GameHistory.Clear();
                    ErrorMessage = string.Empty;
                    if(result.Items.Count == 0)
                    {
                        HasNoHistory = true;
                        NoHistoryGames = "No history of games";
                        TotalPages = 1;
                    }
                    else
                    {
                        foreach (var item in result.Items)
                        {
                            GameHistory.Add(GameHistoryRow.From(item));
                        }

                        TotalPages = Math.Max(1, (int)Math.Ceiling(result.Total / 10.0));
                    }
                }
            }catch (Exception ex)
            {
                Debug.WriteLine($"Failed to load history in the editor: {ex.Message}");
            }

        }

        // Next game history page button
        [RelayCommand]
        private async Task NextPage()
        {
            if (CanGoNextPage)
            {
                CurrentPage++;
                await LoadHistoryAsync();
            }
        }

        // Previous game history page button
        [RelayCommand]
        private async Task PreviousPage()
        {
            if (CanGoPrevPage)
            {
                CurrentPage--;
                await LoadHistoryAsync();
            }
        }

        partial void OnSelectedGameChanged(GameHistoryRow? value)
        {
            if (value != null)
            {
                _ = LoadSgfForReviewAsync(value.Id);
            }
        }

        // Sgf load for game review
        private async Task LoadSgfForReviewAsync(int gameId)
        {
            try
            {
                string sgfString = string.Empty;

                if (_isLocalHistory)
                {
                    sgfString = await _localDbService.GetLocalSgfAsync(gameId);
                }
                else
                {
                    sgfString = SelectedGame?.SgfContent ?? string.Empty;
                }

                if (!string.IsNullOrEmpty(sgfString))
                {
                    var parsed = SgfParser.ParseForEditor(sgfString);

                    MoveHistory.Clear();
                    Markers.Clear();

                    Board = new GoBoard(parsed.BoardSize);
                    MoveHistory.AddRange(parsed.Moves);

                    CurrentMoveIndex = 0;
                    CurrentPlacingColor = Stone.Black;

                    // Jump to end of game for review
                    CurrentMoveIndex = MoveHistory.Count;
                    ReplayMoves();
                }
            }catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error loading SGF: {ex.Message}");
                System.Diagnostics.Debug.WriteLine(ex.StackTrace);
            }
        }

        // Check if the sgf file can be loaded
        public bool TryLoadSgf(string sgf)
        {
            try
            {
                ErrorMessage = null;

                if (string.IsNullOrWhiteSpace(sgf))
                {
                    ErrorImportSgfMessage = "SGF content is empty.";
                    return false;
                }

                var parsed = SgfParser.ParseForEditor(sgf);

                _setupStones.Clear();
                _setupStones.AddRange(parsed.SetupStones);

                MoveHistory.Clear();
                Markers.Clear();

                Board = new GoBoard(parsed.BoardSize);

                MoveHistory.AddRange(parsed.Moves);

                // Start at the end of the imported game
                CurrentMoveIndex = MoveHistory.Count;

                ReplayMoves();

                return true;
            }
            catch(Exception ex)
            {
                ErrorImportSgfMessage = $"Could not load SGF: {ex.Message}";
                return false;
            }
        }
    }
}
