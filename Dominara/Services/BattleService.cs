using Dominara.Models;

namespace Dominara.Services
{
    public class BattleService
    {

        // Starts an attack after checking that the participant and both countries are eligible.
        public void StartAttack(
            Game game,
            string playerId,
            string attackingCountryId,
            string defendingCountryId)
        {
            ArgumentNullException.ThrowIfNull(game);

            // Validate the supplied IDs.
            if (string.IsNullOrWhiteSpace(playerId) ||
                string.IsNullOrWhiteSpace(attackingCountryId) ||
                string.IsNullOrWhiteSpace(defendingCountryId))
            {
                throw new ArgumentException(
                    "A player ID and both country IDs are required.");
            }

            // A country cannot attack itself.
            if (attackingCountryId == defendingCountryId)
            {
                throw new InvalidOperationException(
                    "A country cannot attack itself.");
            }

            // Prevent a new attack from starting while another attack is active.
            if (game.IsAttackInProgress)
            {
                throw new InvalidOperationException(
                    "Another attack is already in progress.");
            }

            // Validate the current turn position.
            if (game.CurrentTurnIndex < 0 ||
                game.CurrentTurnIndex >= game.Players.Count)
            {
                throw new InvalidOperationException(
                    "The current turn information is invalid.");
            }

            var currentPlayer = game.Players[game.CurrentTurnIndex];

            // Only the participant whose turn it is may start an attack.
            if (currentPlayer.Id != playerId)
            {
                throw new InvalidOperationException(
                    "It is not this participant's turn.");
            }

            // Eliminated participants cannot attack.
            if (currentPlayer.IsEliminated)
            {
                throw new InvalidOperationException(
                    "An eliminated participant cannot attack.");
            }

            // Each participant may launch only one attack per turn.
            if (currentPlayer.HasAttackedThisTurn)
            {
                throw new InvalidOperationException(
                    "You have already used your attack this turn.");
            }

            // Find the attacking and defending countries in the current game.
            var attackingCountry = game.Countries.FirstOrDefault(
                country => country.CountryId == attackingCountryId);

            var defendingCountry = game.Countries.FirstOrDefault(
                country => country.CountryId == defendingCountryId);

            if (attackingCountry == null || defendingCountry == null)
            {
                throw new InvalidOperationException(
                    "One or both countries could not be found in this game.");
            }

            // The attacking country must belong to the current participant.
            if (attackingCountry.OwnerPlayerId != playerId)
            {
                throw new InvalidOperationException(
                    "You can only attack using a country you control.");
            }

            // The defending country must belong to another participant.
            if (defendingCountry.OwnerPlayerId == playerId)
            {
                throw new InvalidOperationException(
                    "You cannot attack a country you already control.");
            }

            // The attacking country needs at least two soldiers.
            if (attackingCountry.Soldiers < 2)
            {
                throw new InvalidOperationException(
                    "At least two soldiers are required to attack.");
            }

            // The defending country must have soldiers available to defend itself.
            if (defendingCountry.Soldiers < 1)
            {
                throw new InvalidOperationException(
                    "The defending country has no soldiers remaining.");
            }

            // Store the attack information so that subsequent battle phases use the same countries.
            game.IsAttackInProgress = true;
            game.ActiveAttackerPlayerId = playerId;
            game.ActiveAttackingCountryId = attackingCountryId;
            game.ActiveDefendingCountryId = defendingCountryId;
            // Reset the phase counter for the new attack.
            game.ActiveBattlePhaseNumber = 0;

            // Record that this participant has used their attack for the current turn.
            currentPlayer.HasAttackedThisTurn = true;

            game.UpdatedAt = DateTime.UtcNow;
        }

        // Rolls and compares the dice for one phase of an active battle.
        public BattlePhaseResult ResolveBattlePhase(Game game)
        {
            ArgumentNullException.ThrowIfNull(game);

            // A battle phase can only be resolved after an attack has started.
            if (!game.IsAttackInProgress ||
                string.IsNullOrWhiteSpace(game.ActiveAttackingCountryId) ||
                string.IsNullOrWhiteSpace(game.ActiveDefendingCountryId))
            {
                throw new InvalidOperationException(
                    "There is no active attack to resolve.");
            }

            // Retrieve the two countries involved in the active attack.
            var attackingCountry = game.Countries.FirstOrDefault(
                country => country.CountryId == game.ActiveAttackingCountryId);

            var defendingCountry = game.Countries.FirstOrDefault(
                country => country.CountryId == game.ActiveDefendingCountryId);

            if (attackingCountry == null || defendingCountry == null)
            {
                throw new InvalidOperationException(
                    "An attacking or defending country could not be found.");
            }

            // Calculate the soldiers available to fight while leaving one behind.
            int availableAttackers = attackingCountry.Soldiers - 1;

            // The number of dice is limited by the smaller fighting force.
            int diceCount = Math.Min(
                availableAttackers,
                defendingCountry.Soldiers);

            if (diceCount < 1)
            {
                throw new InvalidOperationException(
                    "There are not enough soldiers available to resolve this battle.");
            }

            // Record the next resolved phase of the active attack.
            game.ActiveBattlePhaseNumber++;

            // Prepare a result object to record everything that happens in this phase.
            var result = new BattlePhaseResult
            {
                AttackingCountryId = attackingCountry.CountryId,
                DefendingCountryId = defendingCountry.CountryId
            };

            // Roll one six-sided die for each participating soldier on both sides.
            for (int i = 0; i < diceCount; i++)
            {
                result.AttackerDice.Add(Random.Shared.Next(1, 7));
                result.DefenderDice.Add(Random.Shared.Next(1, 7));
            }

            // Compare each attacking die with its corresponding defending die.
            for (int i = 0; i < diceCount; i++)
            {
                int attackerRoll = result.AttackerDice[i];
                int defenderRoll = result.DefenderDice[i];

                // The lower roll loses one soldier; a tie causes no losses.
                if (attackerRoll > defenderRoll)
                {
                    result.DefenderLosses++;
                }
                else if (attackerRoll < defenderRoll)
                {
                    result.AttackerLosses++;
                }
            }

            // Apply the losses after all dice pairs have been compared.
            attackingCountry.Soldiers -= result.AttackerLosses;
            defendingCountry.Soldiers -= result.DefenderLosses;

            // Check whether the defending country has lost all its soldiers.
            if (defendingCountry.Soldiers == 0)
            {
                result.Outcome = BattleOutcome.DefenderDefeated;
                result.IsAttackOver = true;

                // Keep the attack details temporarily so ConquestService
                // can verify the attack before transferring country ownership.
            }
            // Check whether the attacker has been reduced to one soldier.
            else if (attackingCountry.Soldiers == 1)
            {
                result.Outcome = BattleOutcome.AttackerStopped;
                result.IsAttackOver = true;

                // Clear the active attack because the attacker cannot continue.
                ClearActiveAttack(game);
            }
            else
            {
                // Both countries still have soldiers, so another phase is possible.
                result.Outcome = BattleOutcome.Ongoing;
                result.IsAttackOver = false;
            }

            game.UpdatedAt = DateTime.UtcNow;

            return result;
        }

        // Allows the attacking participant to stop an active attack voluntarily.
        public void StopAttack(Game game, string playerId)
        {
            ArgumentNullException.ThrowIfNull(game);

            // Validate the participant ID.
            if (string.IsNullOrWhiteSpace(playerId))
            {
                throw new ArgumentException(
                    "A player ID is required.",
                    nameof(playerId));
            }

            // Confirm that an attack is currently active.
            if (!game.IsAttackInProgress)
            {
                throw new InvalidOperationException(
                    "There is no active attack to stop.");
            }

            // Only the participant who started the attack may stop it.
            if (game.ActiveAttackerPlayerId != playerId)
            {
                throw new InvalidOperationException(
                    "Only the participant who started the attack can stop it.");
            }

            // Ending the attack does not restore soldiers already lost.
            ClearActiveAttack(game);

            game.UpdatedAt = DateTime.UtcNow;
        }

        // Clears the information about an attack after it has ended.
        private static void ClearActiveAttack(Game game)
        {
            game.IsAttackInProgress = false;
            game.ActiveAttackerPlayerId = null;
            game.ActiveAttackingCountryId = null;
            game.ActiveDefendingCountryId = null;
        }
    }
}
