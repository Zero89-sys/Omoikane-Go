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
using System.Linq;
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

    //Game tree
    public class GameTreeNode : ObservableObject
    {
        public MoveRecord? Move { get; set; }
        public GameTreeNode? Parent { get; set; }
        public ObservableCollection<GameTreeNode> Children { get; } = new();
        public List<SgfSetupStone> SetupStones { get; set; } = new();
        public string? Comment { get; set; }

        // Move display in the TreeView
        public string DisplayText
        {
            get
            {
                if(Move == null)
                {
                    return "Start";
                }
                string colorStr = Move.Color == Stone.Black ? "B" : "W";
                if(Move.IsPass)
                {
                    return $"{colorStr} Pass";
                }

                // Position
                char xChar = (char)('a' + Move.X);
                char yChar = (char)('a' + Move.Y);
                return $"{colorStr} {xChar}{yChar}";
            }
        }
    }

    public partial class EditorViewModel : ViewModelBase
    {
        private readonly ApiClient _apiClient;
        private readonly LocalDbService _localDbService;
        private bool _isLocalHistory = false;
        public GoBoard Board { get; set; }
        public List<BoardMarker> Markers { get; } = new();

        public GameTreeNode RootNode { get; private set; } = new();
        [ObservableProperty]
        public GameTreeNode _currentNode = new();
        [ObservableProperty]
        private ObservableCollection<GameTreeNode> _treeRoot = new();
        [ObservableProperty]
        private GameTreeNode? _selectedTreeNode;
        public string CurrentComment => CurrentNode?.Comment ?? string.Empty;
        partial void OnSelectedTreeNodeChanged(GameTreeNode? value)
        {
            if(value != null && value != CurrentNode)
            {
                CurrentNode = value;
                ReplayMoves();
            }
        }
        partial void OnCurrentNodeChanged(GameTreeNode value)
        {
            if(SelectedTreeNode != value)
            {
                SelectedTreeNode = value;
            }
            OnPropertyChanged(nameof(CurrentComment));
        }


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
            RootNode = new GameTreeNode();
            CurrentNode = RootNode;
            TreeRoot.Clear();
            TreeRoot.Add(RootNode);

            Board = new GoBoard(Board.Size);
            Markers.Clear();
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
            RootNode = new GameTreeNode();
            CurrentNode = RootNode;
            TreeRoot.Clear();
            TreeRoot.Add(RootNode);

            Board = new GoBoard(size);
            Markers.Clear();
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
            var existingChild = CurrentNode.Children.FirstOrDefault(c =>
                c.Move != null && !c.Move.IsPass && c.Move.X == x && c.Move.Y == y && c.Move.Color == CurrentPlacingColor);

            if(existingChild != null)
            {
                CurrentNode = existingChild;
            }
            else
            {
                // New branch creation
                var newMove = new MoveRecord(CurrentPlacingColor, x, y, false);
                var newNode = new GameTreeNode
                {
                    Move = newMove,
                    Parent = CurrentNode
                };
                CurrentNode.Children.Add(newNode);
                CurrentNode = newNode;
            }

            ReplayMoves();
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

            var existing = CurrentNode.SetupStones.FirstOrDefault(s => s.X == x && s.Y == y);
            if(existing != null)
            {
                if(existing.Color == Stone.Black)
                {
                    existing.Color = Stone.White;
                }
                else
                {
                    CurrentNode.SetupStones.Remove(existing);
                }
            }
            else
            {
                CurrentNode.SetupStones.Add(new SgfSetupStone
                {
                    X = x,
                    Y = y,
                    Color = Stone.Black,
                });
            }

            ReplayMoves();
        }


        // Next move
        [RelayCommand]
        private void StepForward()
        {
            if(CurrentNode.Children.Count > 0)
            {
                CurrentNode = CurrentNode.Children[0];
                ReplayMoves();
            }
        }

        // Previous move
        [RelayCommand]
        private void StepBack()
        {
            if(CurrentNode.Parent != null)
            {
                CurrentNode = CurrentNode.Parent;
                ReplayMoves();
            }
        }

        // The beggining of the game
        [RelayCommand]
        private void GoToStart()
        {
            CurrentNode = RootNode;
            ReplayMoves();
        }

        // The game end of the game
        [RelayCommand]
        private void GoToEnd()
        {
            while(CurrentNode.Children.Count > 0)
            {
                CurrentNode = CurrentNode.Children[0];
            }
            ReplayMoves();
        }

        // Pass
        [RelayCommand]
        private void Pass()
        {
            var existingChild = CurrentNode.Children.FirstOrDefault(c =>
                c.Move != null && c.Move.IsPass && c.Move.Color == CurrentPlacingColor);

            if(existingChild != null)
            {
                CurrentNode = existingChild;
            }
            else
            {
                var newMove = new MoveRecord(CurrentPlacingColor, -1, -1, true);
                var newNode = new GameTreeNode
                {
                    Move = newMove,
                    Parent = CurrentNode
                };
                CurrentNode.Children.Add(newNode);
                CurrentNode = newNode;
            }
            
            ReplayMoves();
        }

        // Reload of the board
        private void ReplayMoves()
        {
            Board.Reset();

            // Path trace from current node up to root
            var path = new List<GameTreeNode>();
            var temp = CurrentNode;
            while(temp != null)
            {
                path.Add(temp);
                temp = temp.Parent;
            }
            path.Reverse();

            // Setup stones
            foreach(var node in path)
            {
                foreach(var setup in node.SetupStones)
                {
                    if(Board.IsOnBoard(setup.X, setup.Y))
                    {
                        Board.Board[setup.X, setup.Y] = setup.Color;
                    }
                }
            }

            // Replay moves
            CurrentPlacingColor = Stone.Black;

            foreach(var node in path)
            {
                if (node.Move != null)
                {
                    if (node.Move.IsPass)
                    {
                        Board.Pass(node.Move.Color);
                        CurrentPlacingColor = node.Move.Color == Stone.Black ? Stone.White : Stone.Black;
                    }
                    else
                    {
                        bool placed = Board.PlaceStone(node.Move.X, node.Move.Y, node.Move.Color);
                        if (placed)
                        {
                            Board.SwitchTurnAfterMove();
                            CurrentPlacingColor = Board.CurrentPlayer;
                        }
                        else
                        {
                            // For illegal moves
                            CurrentPlacingColor = node.Move.Color == Stone.Black ? Stone.White : Stone.Black;
                        }
                    }
                }
            }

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
                    var root = SgfParser.ParseToTree(sgfString, out int size);
                    RootNode = root;
                    CurrentNode = RootNode;

                    TreeRoot.Clear();
                    TreeRoot.Add(RootNode);

                    Board = new GoBoard(size);
                    Markers.Clear();
                    IsEditMode = false;

                    while (CurrentNode.Children.Count > 0)
                    {
                        CurrentNode = CurrentNode.Children[0];
                    }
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
                ErrorImportSgfMessage = null;

                if (string.IsNullOrWhiteSpace(sgf))
                {
                    ErrorImportSgfMessage = "SGF content is empty.";
                    return false;
                }

                var root = SgfParser.ParseToTree(sgf, out int size);
                RootNode = root;
                CurrentNode = RootNode;

                TreeRoot.Clear();
                TreeRoot.Add(RootNode);

                Board = new GoBoard(size);
                Markers.Clear();
                IsEditMode = false;

                while(CurrentNode.Children.Count > 0)
                {
                    CurrentNode = CurrentNode.Children[0];
                }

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
