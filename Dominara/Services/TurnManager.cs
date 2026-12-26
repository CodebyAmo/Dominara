using Dominara.Models;

namespace Dominara.Services
{
    public class TurnManager
    {

        // Returns the participant whose turn it currently is.
        public GamePlayer GetCurrentPlayer(Game game)
        {
            ValidateGame(game);

            var currentPlayer = game.Players[game.CurrentTurnIndex];

            // An eliminated participant cannot take another turn.
            if (currentPlayer.IsEliminated)
            {
                throw new InvalidOperationException(
                    "The current participant has been eliminated. " +
                    "Advance to the next eligible participant.");
            }

            return currentPlayer;
        }

        // Moves the game to the next participant who has not been eliminated.
        public GamePlayer? MoveToNextPlayer(Game game)
        {
            ValidateGame(game);

            int activePlayerCount = game.Players.Count( player => !player.IsEliminated);

            // A game with zero or one active participant needs no further turn.
            // The GameService will handle checking whether the game has ended.
            if (activePlayerCount <= 1)
            {
                return null;
            }

            int playerCount = game.Players.Count;
            int currentIndex = game.CurrentTurnIndex;

            // Check each position in the turn order, starting after the current player.
            for (int step = 1; step <= playerCount; step++)
            {
                int nextIndex = (currentIndex + step) % playerCount;

                // Returning to position zero means a new round has begun.
                if (nextIndex == 0)
                {
                    game.RoundNumber++;
                }

                var nextPlayer = game.Players[nextIndex];

                // Skip participants who have been eliminated.
                if (nextPlayer.IsEliminated)
                {
                    continue;
                }

                // Update the game to point to the next eligible participant.
                game.CurrentTurnIndex = nextIndex;

                // Allow the participant to make one attack during their new turn.
                nextPlayer.HasAttackedThisTurn = false;

                game.UpdatedAt = DateTime.UtcNow;

                return nextPlayer;
            }

            // No eligible participant was found.
            return null;
        }

        // Checks that the game contains valid turn-management information.
        private static void ValidateGame(Game game)
        {
            ArgumentNullException.ThrowIfNull(game);

            if (game.Players == null || game.Players.Count == 0)
            {
                throw new InvalidOperationException(
                    "The game does not contain any participants.");
            }

            if (game.CurrentTurnIndex < 0 ||
                game.CurrentTurnIndex >= game.Players.Count)
            {
                throw new InvalidOperationException(
                    "The current turn index is outside the player list.");
            }

            if (game.RoundNumber < 1)
            {
                throw new InvalidOperationException(
                    "The round number must be at least 1.");
            }
        }

    }
}
