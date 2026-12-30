using Gogame.Data;
using Gogame.Dto;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Gogame.Models
{
    public class LocalDbService
    {
        // Loading game history from local database
        public async Task<GameHistoryPage> GetLocalGamesAsync(int skip, int take)
        {
            using var db = new LocalDbContext();

            var query = db.Games.AsQueryable();
            int total = await query.CountAsync();

            var rows = await query.OrderByDescending(g => g.PlayedAt)
                .ThenByDescending(g => g.Id)
                .Skip(skip)
                .Take(take)
                .ToListAsync();

            var items = rows.Select(g =>
            {
                bool isWin = ParseIsWin(g.Result, g.PlayerColor ?? "B");
                int boardSize = ParseBoardSize(g.SgfContent);

                return new GameHistoryItemDto
                {
                    Id = g.Id,
                    Opponent = !g.VsBot ? "Local game" : string.IsNullOrEmpty(g.BotRating) ? "KataBot" : $"KataBot ({g.BotRating})",
                    OpponentRating = g.BotRating,
                    Result = string.IsNullOrEmpty(g.Result) ? "Unknown" : g.Result,
                    IsWin = isWin,
                    BoardSize = boardSize,
                    PlayedAtUtc = g.PlayedAt
                };
            }).ToList();

            return new GameHistoryPage
            {
                Total = total,
                Items = items
            };
        }

        // Sgf extraction from SQLite
        public async Task<string> GetLocalSgfAsync(int localId)
        {
            using var db = new LocalDbContext();
            var game = await db.Games.FirstOrDefaultAsync(g => g.Id == localId);
            return game?.SgfContent ?? string.Empty;
        }

        // Finding the board size
        private int ParseBoardSize(string sgf)
        {
            if (string.IsNullOrEmpty(sgf)) return 19;

            var match = Regex.Match(sgf, @"SZ\[(\d+)\]");
            if(match.Success && int.TryParse(match.Groups[1].Value, out int size))
            {
                return size;
            }

            return 19;
        }

        // Finding the winner of the game
        private bool ParseIsWin(string result, string playerColor)
        {
            if (string.IsNullOrEmpty(result)) return false;

            bool blackWins = result.StartsWith("B+", StringComparison.OrdinalIgnoreCase);
            bool whiteWins = result.StartsWith("W+", StringComparison.OrdinalIgnoreCase);

            if (playerColor == "B") return blackWins;
            if (playerColor == "W") return whiteWins;

            return false;
        }
    }
}
