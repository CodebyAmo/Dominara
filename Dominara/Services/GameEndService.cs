using Dominara.Models;

namespace Dominara.Services
{
    public class GameEndService
    {

        // Checks whether any participants have been eliminated
        // and whether a participant has won the game.
        public GameEndResult EvaluateGameEnd(Game game)
        {
            ArgumentNullException.ThrowIfNull(game);

            // Only an active game can be evaluated for elimination or victory.
            if (game.Status != GameStatus.InProgress)
            {
                throw new InvalidOperationException(
                    "Only games in progress can be evaluated.");
            }

            // A valid game must contain participants and countries.
            if (game.Players == null || game.Players.Count == 0 ||
                game.Countries == null || game.Countries.Count == 0)
            {
                throw new InvalidOperationException(
                    "The game must contain participants and countries.");
            }

            var result = new GameEndResult();

            // Check each participant to determine whether they still own a country.
            foreach (var player in game.Players)
            {
                int countriesOwned = game.Countries.Count(
                    country => country.OwnerPlayerId == player.Id);

                // A participant with no countries remaining is eliminated.
                if (countriesOwned == 0 && !player.IsEliminated)
                {
                    player.IsEliminated = true;
                    result.EliminatedPlayerIds.Add(player.Id);
                }
            }

            // Check whether any participant owns every country in the game.
            foreach (var player in game.Players)
            {
                int countriesOwned = game.Countries.Count(
                    country => country.OwnerPlayerId == player.Id);

                if (countriesOwned == game.Countries.Count)
                {
                    // Record the winner and mark the game as completed.
                    game.WinnerPlayerId = player.Id;
                    game.Status = GameStatus.Completed;

                    result.WinnerPlayerId = player.Id;
                    result.IsGameCompleted = true;

                    break;
                }
            }

            // Update the timestamp because the game state may have changed.
            game.UpdatedAt = DateTime.UtcNow;

            return result;
        }
    }
}
