using Dominara.Models;

namespace Dominara.Services
{
    public class SoldierTransferService
    {

        // Transfers existing soldiers between two countries controlled by the current player.
        public void TransferSoldiers(
            Game game,
            string playerId,
            string fromCountryId,
            string toCountryId,
            int numberOfSoldiers)
        {
            ArgumentNullException.ThrowIfNull(game);

            // Validate the player ID.
            if (string.IsNullOrWhiteSpace(playerId))
            {
                throw new ArgumentException(
                    "A player ID is required.",
                    nameof(playerId));
            }

            // Validate the country IDs.
            if (string.IsNullOrWhiteSpace(fromCountryId) || string.IsNullOrWhiteSpace(toCountryId))
            {
                throw new ArgumentException(
                    "Both country IDs are required.");
            }

            // A transfer must move soldiers between two different countries.
            if (fromCountryId == toCountryId)
            {
                throw new InvalidOperationException(
                    "You cannot transfer soldiers to the same country.");
            }

            // At least one soldier must be transferred.
            if (numberOfSoldiers <= 0)
            {
                throw new ArgumentOutOfRangeException( nameof(numberOfSoldiers),
                    "The transfer amount must be greater than zero.");
            }

            // Transfers are not allowed while a battle is taking place.
            if (game.IsAttackInProgress)
            {
                throw new InvalidOperationException(
                    "Soldiers cannot be transferred while an attack is in progress.");
            }

            // Only the participant whose turn it is may transfer soldiers.
            if (game.CurrentTurnIndex < 0 ||
                game.CurrentTurnIndex >= game.Players.Count)
            {
                throw new InvalidOperationException(
                    "The current turn information is invalid.");
            }

            var currentPlayer = game.Players[game.CurrentTurnIndex];

            if (currentPlayer.Id != playerId)
            {
                throw new InvalidOperationException(
                    "Only the participant whose turn it is can transfer soldiers.");
            }

            if (currentPlayer.IsEliminated)
            {
                throw new InvalidOperationException(
                    "An eliminated participant cannot transfer soldiers.");
            }

            // Find the country sending soldiers.
            var sourceCountry = game.Countries.FirstOrDefault( country => country.CountryId == fromCountryId);

            // Find the country receiving soldiers.
            var destinationCountry = game.Countries.FirstOrDefault(
                country => country.CountryId == toCountryId);

            if (sourceCountry == null || destinationCountry == null)
            {
                throw new InvalidOperationException(
                    "One or both countries could not be found in this game.");
            }

            // Both countries must belong to the participant making the transfer.
            if (sourceCountry.OwnerPlayerId != playerId || destinationCountry.OwnerPlayerId != playerId)
            {
                throw new InvalidOperationException(
                    "Soldiers can only be transferred between countries you control.");
            }

            // The source country must retain at least one soldier.
            if (numberOfSoldiers >= sourceCountry.Soldiers)
            {
                throw new InvalidOperationException(
                    "The source country must retain at least one soldier.");
            }


            // Calculate the destination's new soldier count and check for overflow.
            int newSoldierCount = checked( destinationCountry.Soldiers + numberOfSoldiers);

            // Apply the transfer after validation.
            sourceCountry.Soldiers -= numberOfSoldiers;
            destinationCountry.Soldiers = newSoldierCount;


            // Record when the game state was last changed.
            game.UpdatedAt = DateTime.UtcNow;
        }

    }
}
