using Dominara.Models;

namespace Dominara.Services
{
    public class ConquestService
    {

        // Calculates the number of bonus soldiers awarded for conquering a country.
        public int CalculateConquestReward(int originalSoldiers)
        {
            // The original soldier value must be a valid positive number.
            if (originalSoldiers < 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(originalSoldiers),
                    "The original soldier value must be at least one.");
            }

            // The reward is half the original soldier value, rounded down,
            // but it can never be less than two soldiers.
            return Math.Max(2, originalSoldiers / 2);
        }

        // Transfers ownership of a defeated country and applies the conquest reward.
        public int ConquerCountry(
            Game game,
            string playerId,
            string attackingCountryId,
            string defendingCountryId,
            int additionalSoldiersToTransfer)
        {
            ArgumentNullException.ThrowIfNull(game);

            // Validate the IDs required to identify the conquest.
            if (string.IsNullOrWhiteSpace(playerId) ||
                string.IsNullOrWhiteSpace(attackingCountryId) ||
                string.IsNullOrWhiteSpace(defendingCountryId))
            {
                throw new ArgumentException(
                    "A player ID and both country IDs are required.");
            }

            // Conquests are only allowed while the game is in progress.
            if (game.Status != GameStatus.InProgress)
            {
                throw new InvalidOperationException(
                    "Conquests are only allowed while the game is in progress.");
            }

            // A conquest must result from an attack that is currently awaiting its outcome.
            if (!game.IsAttackInProgress)
            {
                throw new InvalidOperationException(
                    "There is no active attack to complete a conquest.");
            }

            // Confirm that the supplied player and countries match the active attack.
            if (game.ActiveAttackerPlayerId != playerId ||
                game.ActiveAttackingCountryId != attackingCountryId ||
                game.ActiveDefendingCountryId != defendingCountryId)
            {
                throw new InvalidOperationException(
                    "The conquest details do not match the active attack.");
            }

            // Confirm that the attacking participant still has the current turn.
            if (game.CurrentTurnIndex < 0 ||
                game.CurrentTurnIndex >= game.Players.Count ||
                game.Players[game.CurrentTurnIndex].Id != playerId)
            {
                throw new InvalidOperationException(
                    "Only the current participant can complete this conquest.");
            }

            // A country cannot conquer itself.
            if (attackingCountryId == defendingCountryId)
            {
                throw new InvalidOperationException(
                    "A country cannot conquer itself.");
            }

            // The additional transfer amount cannot be negative.
            if (additionalSoldiersToTransfer < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(additionalSoldiersToTransfer),
                    "The transfer amount cannot be negative.");
            }

            // Find both countries involved in the conquest.
            var attackingCountry = game.Countries.FirstOrDefault(
                country => country.CountryId == attackingCountryId);

            var defendingCountry = game.Countries.FirstOrDefault(
                country => country.CountryId == defendingCountryId);

            if (attackingCountry == null || defendingCountry == null)
            {
                throw new InvalidOperationException(
                    "One or both countries could not be found in this game.");
            }

            // Confirm that the attacking country belongs to the conquering player.
            if (attackingCountry.OwnerPlayerId != playerId)
            {
                throw new InvalidOperationException(
                    "The attacking country does not belong to this player.");
            }

            // The attacking country must still have at least one soldier.
            if (attackingCountry.Soldiers < 1)
            {
                throw new InvalidOperationException(
                    "The attacking country must have at least one soldier remaining.");
            }

            // The defending country must have lost all its soldiers.
            if (defendingCountry.Soldiers != 0)
            {
                throw new InvalidOperationException(
                    "A country can only be conquered after losing all its soldiers.");
            }

            // Prevent a country from being conquered more than once.
            if (defendingCountry.OwnerPlayerId == playerId)
            {
                throw new InvalidOperationException(
                    "You already control this country.");
            }

            // The attacker must retain at least one soldier after the transfer.
            if (additionalSoldiersToTransfer >= attackingCountry.Soldiers)
            {
                throw new InvalidOperationException(
                    "The attacking country must retain at least one soldier.");
            }

            // Calculate the reward using the country's original soldier value,
            // not the number of soldiers it had immediately before defeat.
            int conquestReward = CalculateConquestReward(
                defendingCountry.InitialSoldiers);

            // Calculate the new soldier count before changing either country.
            // The checked operation prevents an integer overflow.
            int newDefendingSoldierCount = checked(
                conquestReward + additionalSoldiersToTransfer);

            // Apply the player's chosen transfer.
            attackingCountry.Soldiers -= additionalSoldiersToTransfer;

            // Give the defeated country to the conquering player.
            defendingCountry.OwnerPlayerId = playerId;

            // Place the reward and transferred soldiers in the conquered country.
            defendingCountry.Soldiers = newDefendingSoldierCount;

            // Record when the game state was last changed.
            game.UpdatedAt = DateTime.UtcNow;

            // Clear the completed attack after the conquest has been processed.
            game.IsAttackInProgress = false;
            game.ActiveAttackerPlayerId = null;
            game.ActiveAttackingCountryId = null;
            game.ActiveDefendingCountryId = null;

            // Return the reward so it can be recorded in the game event history.
            return conquestReward;
        }
    }
}
