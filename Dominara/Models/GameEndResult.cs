namespace Dominara.Models
{
    // Stores the results of checking whether a game has ended.
    public class GameEndResult
    {
        // Contains the IDs of participants eliminated during this check.
        public List<string> EliminatedPlayerIds { get; set; } = new();

        // Contains the winner's ID when a participant controls every country.
        public string? WinnerPlayerId { get; set; }

        // Indicates whether the game has reached its victory condition.
        public bool IsGameCompleted { get; set; }
    }
}
