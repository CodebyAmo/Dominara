using Dominara.Models;

namespace Dominara.Services
{
    public class ReinforcementService
    {

        // Calculates the number of reinforcement soldiers a player receives.
        public int CalculateReinforcements(Game game, string playerId)
        {
            ArgumentNullException.ThrowIfNull(game);

            if (string.IsNullOrWhiteSpace(playerId))
            {
                throw new ArgumentException(
                    "A player ID is required.",
                    nameof(playerId));
            }

            // Find the participant requesting reinforcements.
            var player = game.Players.FirstOrDefault(
                participant => participant.Id == playerId);

            if (player == null)
            {
                throw new InvalidOperationException(
                    "The participant does not belong to this game.");
            }

            // Reinforcements only become available from Round 2.
            if (game.RoundNumber < 2 || player.IsEliminated)
            {
                return 0;
            }

            // Count the countries currently controlled by this participant.
            int controlledCountryCount = game.Countries.Count(
                country => country.OwnerPlayerId == playerId);

            // Each controlled country provides two reinforcement soldiers.
            return checked(controlledCountryCount * 2);
        }

        // Distributes a player's reinforcement soldiers among owned countries.
        public void AllocateReinforcements(Game game, string playerId,IReadOnlyDictionary<string, int> allocations)
        {
            ArgumentNullException.ThrowIfNull(game);
            ArgumentNullException.ThrowIfNull(allocations);

            // Validate the participant ID.
            if (string.IsNullOrWhiteSpace(playerId))
            {
                throw new ArgumentException(
                    "A player ID is required.",
                    nameof(playerId));
            }

            var player = game.Players.FirstOrDefault(
                participant => participant.Id == playerId);

            if (player == null)
            {
                throw new InvalidOperationException(
                    "The participant does not belong to this game.");
            }

            if (player.IsEliminated)
            {
                throw new InvalidOperationException(
                    "An eliminated participant cannot allocate reinforcements.");
            }

            if (game.RoundNumber < 2)
            {
                throw new InvalidOperationException(
                    "Reinforcements are only available from Round 2.");
            }

            // Calculate the total number of soldiers available.
            int availableSoldiers = CalculateReinforcements(game, playerId);

            // Prepare validated allocations before changing the game.
            int totalAllocated = 0;

            foreach (var allocation in allocations)
            {
                if (allocation.Value < 0)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(allocations),
                        "Soldier allocations cannot be negative.");
                }

                // Only countries owned by this participant can receive soldiers.
                var country = game.Countries.FirstOrDefault(
                    item => item.CountryId == allocation.Key);

                if (country == null ||
                    country.OwnerPlayerId != playerId)
                {
                    throw new InvalidOperationException(
                        "Soldiers can only be allocated to countries you control.");
                }

                // Check that adding soldiers will not cause an integer overflow.
                _ = checked(country.Soldiers + allocation.Value);

                totalAllocated = checked(totalAllocated + allocation.Value);
            }

            // The player must allocate all available reinforcement soldiers.
            if (totalAllocated != availableSoldiers)
            {
                throw new InvalidOperationException(
                    $"You must allocate exactly {availableSoldiers} soldiers. " +
                    $"You allocated {totalAllocated}.");
            }

            // Apply the allocations only after all validations have passed.
            foreach (var allocation in allocations)
            {
                var country = game.Countries.First(
                    item => item.CountryId == allocation.Key);

                country.Soldiers += allocation.Value;
            }

            // Record when the game state was last changed.
            game.UpdatedAt = DateTime.UtcNow;
        }

    }
}
