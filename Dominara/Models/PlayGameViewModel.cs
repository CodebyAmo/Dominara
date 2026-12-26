
using Dominara.Models;

namespace Dominara.Models
{
    // Contains the information needed to display
    // the Dominara game dashboard.
    public sealed class PlayGameViewModel
    {
        // The current game and its countries and players.
        public Game Game { get; set; } = new();

        // Events that have occurred during the game.
        public List<GameEvent> Events { get; set; } = new();

        // Indicates whether this browser can control the game.
        public bool CanControl { get; set; }

        // Optional message displayed to the user.
        public string? Notice { get; set; }

        // Find the human participant.
        public GamePlayer Human =>
            Game.Players.First(
                player => player.Type == PlayerType.Human);

        // Find the participant whose turn is active.
        public GamePlayer? CurrentPlayer =>
            Game.CurrentTurnIndex >= 0 &&
            Game.CurrentTurnIndex < Game.Players.Count
                ? Game.Players[Game.CurrentTurnIndex]
                : null;

        // Determine whether it is the human player's turn.
        public bool HumanTurn =>
            CurrentPlayer?.Id == Human.Id;

        // Allow gameplay actions only when permitted.
        public bool CanAct =>
            CanControl &&
            HumanTurn &&
            Game.Status == GameStatus.InProgress;

        // Determine whether an NPC is currently playing.
        public bool NpcTurn =>
            CurrentPlayer?.Type == PlayerType.NPC &&
            Game.Status == GameStatus.InProgress;
    }
}
