
using Dominara.Models;

namespace Dominara.Services
{
    public class BattleCommentaryService
    {
        // Generates accurate commentary for one completed battle phase.
        public Task<string> GenerateCommentaryAsync(
            Game game,
            BattlePhaseResult battlePhase,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(game);
            ArgumentNullException.ThrowIfNull(battlePhase);

            cancellationToken.ThrowIfCancellationRequested();

            // Validate that both sides have corresponding dice results.
            if (battlePhase.AttackerDice == null ||
                battlePhase.DefenderDice == null ||
                battlePhase.AttackerDice.Count == 0 ||
                battlePhase.AttackerDice.Count !=
                    battlePhase.DefenderDice.Count)
            {
                throw new InvalidOperationException(
                    "The attacking and defending dice results are invalid.");
            }

            // Retrieve the countries involved in the battle.
            var attackingCountry = game.Countries.FirstOrDefault(
                country =>
                    country.CountryId == battlePhase.AttackingCountryId);

            var defendingCountry = game.Countries.FirstOrDefault(
                country =>
                    country.CountryId == battlePhase.DefendingCountryId);

            if (attackingCountry == null || defendingCountry == null)
            {
                throw new InvalidOperationException(
                    "An attacking or defending country could not be found.");
            }

            // Identify the participants controlling the countries.
            var attacker = game.Players.FirstOrDefault(
                player =>
                    player.Id == attackingCountry.OwnerPlayerId);

            var defender = game.Players.FirstOrDefault(
                player =>
                    player.Id == defendingCountry.OwnerPlayerId);

            if (attacker == null || defender == null)
            {
                throw new InvalidOperationException(
                    "The battle participants could not be identified.");
            }

            // Calculate expected losses directly from the dice.
            int expectedAttackerLosses = 0;
            int expectedDefenderLosses = 0;

            var pairDescriptions = new List<string>();

            for (int i = 0; i < battlePhase.AttackerDice.Count; i++)
            {
                int attackerRoll = battlePhase.AttackerDice[i];
                int defenderRoll = battlePhase.DefenderDice[i];

                // Validate the dice values.
                if (attackerRoll < 1 || attackerRoll > 6 ||
                    defenderRoll < 1 || defenderRoll > 6)
                {
                    throw new InvalidOperationException(
                        "A dice result is outside the valid range of 1 to 6.");
                }

                if (attackerRoll > defenderRoll)
                {
                    expectedDefenderLosses++;

                    pairDescriptions.Add(
                        $"{attackingCountry.CountryName} rolled " +
                        $"{attackerRoll} against " +
                        $"{defendingCountry.CountryName}'s " +
                        $"{defenderRoll}, winning the comparison.");
                }
                else if (attackerRoll < defenderRoll)
                {
                    expectedAttackerLosses++;

                    pairDescriptions.Add(
                        $"{defendingCountry.CountryName} rolled " +
                        $"{defenderRoll} against " +
                        $"{attackingCountry.CountryName}'s " +
                        $"{attackerRoll}, winning the comparison.");
                }
                else
                {
                    pairDescriptions.Add(
                        $"Both countries rolled {attackerRoll}, " +
                        "resulting in a tie.");
                }
            }

            // Ensure the reported losses agree with the dice.
            if (battlePhase.AttackerLosses != expectedAttackerLosses ||
                battlePhase.DefenderLosses != expectedDefenderLosses)
            {
                throw new InvalidOperationException(
                    "The reported soldier losses do not match the actual dice results.");
            }

            // The game engine's soldier counts are authoritative.
            if (attackingCountry.Soldiers < 0 ||
                defendingCountry.Soldiers < 0)
            {
                throw new InvalidOperationException(
                    "A country cannot have a negative soldier count.");
            }

            // Construct factual commentary using actual game information.
            string diceSummary = string.Join(" ", pairDescriptions);

            string lossSummary =
                $"{attackingCountry.CountryName} lost " +
                $"{battlePhase.AttackerLosses} soldier(s), while " +
                $"{defendingCountry.CountryName} lost " +
                $"{battlePhase.DefenderLosses} soldier(s).";

            string remainingSummary =
                $"{attackingCountry.CountryName} now has " +
                $"{attackingCountry.Soldiers} soldiers remaining, while " +
                $"{defendingCountry.CountryName} has " +
                $"{defendingCountry.Soldiers} soldiers remaining.";

            string outcomeSummary;

            if (battlePhase.Outcome == BattleOutcome.DefenderDefeated)
            {
                if (defendingCountry.Soldiers != 0)
                {
                    throw new InvalidOperationException(
                        "The defender cannot be defeated while soldiers remain.");
                }

                outcomeSummary =
                    $"{defendingCountry.CountryName} has been defeated. " +
                    "The attacker has won this battle.";
            }
            else if (battlePhase.Outcome == BattleOutcome.AttackerStopped)
            {
                if (attackingCountry.Soldiers != 1)
                {
                    throw new InvalidOperationException(
                        "The attacker-stopped outcome requires exactly one remaining soldier.");
                }

                outcomeSummary =
                    $"{attackingCountry.CountryName} has reached one soldier " +
                    "and can no longer continue attacking.";
            }
            else
            {
                if (defendingCountry.Soldiers < 1 ||
                    attackingCountry.Soldiers < 2)
                {
                    throw new InvalidOperationException(
                        "The battle cannot remain ongoing with these soldier counts.");
                }

                outcomeSummary =
                    "The battle remains ongoing, and another phase is possible.";
            }

            return Task.FromResult(
                $"Round {game.RoundNumber}: {diceSummary} " +
                $"{lossSummary} {remainingSummary} {outcomeSummary}");
        }
    }
}
