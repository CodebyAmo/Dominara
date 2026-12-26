
using Dominara.Models;
using System.Text.Json;

namespace Dominara.Services
{
    public class NpcStrategyService
    {
        private readonly GroqAiService _groqAiService;

        // Controls how JSON responses are converted into C# objects.
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };

        // Defines the exact JSON structure required for an NPC turn decision.
        private static readonly object NpcDecisionSchema = new
        {
            type = "object",

            properties = new
            {
                reinforcementAllocations = new
                {
                    type = "array",
                    items = new
                    {
                        type = "object",
                        properties = new
                        {
                            countryId = new { type = "string" },
                            soldiers = new { type = "integer" }
                        },
                        required = new[]
                        {
                            "countryId",
                            "soldiers"
                        },
                        additionalProperties = false
                    }
                },

                reinforcementReason = new { type = "string" },

                soldierTransfers = new
                {
                    type = "array",
                    items = new
                    {
                        type = "object",
                        properties = new
                        {
                            fromCountryId = new { type = "string" },
                            toCountryId = new { type = "string" },
                            soldiers = new { type = "integer" }
                        },
                        required = new[]
                        {
                            "fromCountryId",
                            "toCountryId",
                            "soldiers"
                        },
                        additionalProperties = false
                    }
                },

                transferReason = new { type = "string" },

                shouldAttack = new { type = "boolean" },

                attackingCountryId = new { type = "string" },

                targetCountryId = new { type = "string" },

                attackReason = new { type = "string" }
            },

            required = new[]
            {
                "reinforcementAllocations",
                "reinforcementReason",
                "soldierTransfers",
                "transferReason",
                "shouldAttack",
                "attackingCountryId",
                "targetCountryId",
                "attackReason"
            },

            additionalProperties = false
        };

        // Defines the exact JSON structure required when an NPC
        // decides whether to continue or stop an active attack.
        private static readonly object NpcAttackContinuationSchema = new
        {
            type = "object",

            properties = new
            {
                continueAttack = new
                {
                    type = "boolean"
                },

                explanation = new
                {
                    type = "string"
                },

                commentary = new
                {
                    type = "string"
                }
            },

            required = new[]
            {
                "continueAttack",
                "explanation",
                "commentary"
            },

            additionalProperties = false
        };

        // Instructions that explain the NPC's role and the game rules.
        private const string SystemPrompt = """
            You are the strategic decision-making AI for Dominara,
            a geopolitical territory-conquest strategy game.

            Your objective is to help your NPC participant conquer
            all ten countries and win the game.

            You must analyse the complete game situation before
            making strategic decisions.

            GAME RULES:

            1. Each participant owns one or more countries.
            2. You may only manage countries owned by your NPC.
            3. You may attack any opponent's country.
               Geographical proximity does not matter.
            4. You may attack only once during your turn.
            5. A country must retain at least one soldier after
               transferring soldiers out of it.
            6. An attacking country must retain at least one
               soldier when launching an attack.
            7. At least two soldiers must be available in an
               attacking country before an attack.
            8. Reinforcements must be allocated completely.
            9. Each country receives two new soldiers per country
               controlled at the beginning of its turn from Round 2.
            10. Soldiers can only be transferred between countries
                owned by the same participant.
            11. Eliminated participants cannot take actions.
            12. Only one attack is allowed per turn.

            DECISION ORDER:

            First, decide how to allocate pending reinforcements.

            Second, consider whether transferring soldiers between
            your own countries would improve your position.

            Third, decide whether to attack or skip your turn.

            STRATEGIC GUIDANCE:

            - Evaluate the number of soldiers in your countries.
            - Compare your strength with possible enemy targets.
            - Prefer attacks that have a reasonable chance of success.
            - Avoid unnecessarily weakening a country that you own.
            - Concentrate soldiers when doing so improves your
              attacking capability.
            - Consider the possibility of being attacked by opponents.
            - Avoid wasting an attack when no favourable opportunity
              exists.
            - Make decisions that contribute towards conquering all
              ten countries.

            REINFORCEMENT RULES:

            Allocate exactly the number of pending reinforcements.
            Allocate them only to countries you own.
            Never allocate a negative number of soldiers.
            If there are no pending reinforcements, return an empty
            reinforcementAllocations array.

            TRANSFER RULES:

            Transfers must involve two different countries owned
            by your NPC.
            The source country must retain at least one soldier.
            Use an empty soldierTransfers array when no transfer
            is necessary.

            ATTACK RULES:

            If you have already attacked during the current turn,
            you must not select another attack.

            If you decide to attack, select a valid country you own
            with at least two soldiers after your proposed transfers.
            Select a country owned by an opponent as the target.

            If you decide to skip, set shouldAttack to false and
            return empty strings for attackingCountryId and
            targetCountryId.

            IMPORTANT:

            You only recommend actions.
            The C# application will validate and execute them.
            Never invent country IDs or participant IDs.
            Use only IDs provided in the game information.
            Do not calculate dice rolls or change soldier counts.
            Provide a short, meaningful explanation for every
            strategic decision.
            """;

        // Provides the AI service required to generate NPC decisions.
        public NpcStrategyService(GroqAiService groqAiService)
        {
            _groqAiService = groqAiService;
        }

        // Generates a strategic plan for an NPC whose turn is active.
        public async Task<NpcTurnDecision> GenerateTurnDecisionAsync(
            Game game,
            string npcPlayerId,
            CancellationToken cancellationToken = default)
        {
            // Validate the supplied game and participant information.
            ArgumentNullException.ThrowIfNull(game);

            if (string.IsNullOrWhiteSpace(npcPlayerId))
            {
                throw new ArgumentException(
                    "A valid NPC participant ID is required.",
                    nameof(npcPlayerId));
            }

            if (game.Status != GameStatus.InProgress)
            {
                throw new InvalidOperationException(
                    "NPC decisions cannot be generated for an inactive game.");
            }

            if (game.Players == null ||
                game.Players.Count == 0 ||
                game.Countries == null)
            {
                throw new InvalidOperationException(
                    "The game does not contain valid participants and countries.");
            }

            if (game.CurrentTurnIndex < 0 ||
                game.CurrentTurnIndex >= game.Players.Count)
            {
                throw new InvalidOperationException(
                    "The current turn index is invalid.");
            }

            // Find the NPC requesting a strategic decision.
            var npcPlayer = game.Players.FirstOrDefault(
                player => player.Id == npcPlayerId);

            if (npcPlayer == null)
            {
                throw new InvalidOperationException(
                    "The requested NPC could not be found.");
            }

            if (npcPlayer.Type != PlayerType.NPC)
            {
                throw new InvalidOperationException(
                    "Only NPC participants can use this strategy service.");
            }

            if (npcPlayer.IsEliminated)
            {
                throw new InvalidOperationException(
                    "An eliminated NPC cannot make decisions.");
            }

            // Ensure the requested NPC is actually taking its turn.
            var currentPlayer = game.Players[game.CurrentTurnIndex];

            if (currentPlayer.Id != npcPlayerId)
            {
                throw new InvalidOperationException(
                    "It is not this NPC's turn.");
            }

            if (game.IsAttackInProgress)
            {
                throw new InvalidOperationException(
                    "An NPC turn decision cannot be generated while an attack is active.");
            }

            // Prepare a summary of every country and its current owner.
            var countryInformation = game.Countries.Select(country =>
            {
                var owner = game.Players.FirstOrDefault(
                    player => player.Id == country.OwnerPlayerId);

                return new
                {
                    countryId = country.CountryId,
                    countryName = country.CountryName,
                    soldiers = country.Soldiers,
                    originalSoldiers = country.InitialSoldiers,
                    ownerPlayerId = country.OwnerPlayerId,
                    ownerName = owner?.DisplayName ?? "Unknown",
                    isOwnedByNpc =
                        country.OwnerPlayerId == npcPlayerId
                };
            }).ToList();

            // Prepare information about every participant.
            var participantInformation = game.Players.Select(player => new
            {
                playerId = player.Id,
                displayName = player.DisplayName,
                participantType = player.Type.ToString(),
                isEliminated = player.IsEliminated,

                countriesControlled = game.Countries.Count(
                    country => country.OwnerPlayerId == player.Id),

                totalSoldiers = game.Countries
                    .Where(country => country.OwnerPlayerId == player.Id)
                    .Sum(country => country.Soldiers)
            }).ToList();

            // Combine the current game information into one object.
            var gameInformation = new
            {
                roundNumber = game.RoundNumber,

                npc = new
                {
                    playerId = npcPlayer.Id,
                    displayName = npcPlayer.DisplayName,
                    pendingReinforcements =
                        npcPlayer.PendingReinforcements,
                    hasAttackedThisTurn =
                        npcPlayer.HasAttackedThisTurn
                },

                participants = participantInformation,

                countries = countryInformation
            };

            // Convert the game information into readable JSON.
            string userPrompt =
                "Analyse the following Dominara game situation. " +
                "Generate a complete strategic decision for the NPC.\n\n" +
                JsonSerializer.Serialize(gameInformation, JsonOptions);

            // Ask Groq to generate a decision matching our JSON schema.
            string aiResponse =
                await _groqAiService.GetStructuredResponseAsync(
                    SystemPrompt,
                    userPrompt,
                    "npc_turn_decision",
                    NpcDecisionSchema,
                    cancellationToken);

            // Convert the structured JSON response into a C# decision object.
            NpcTurnDecision? decision;

            try
            {
                decision = JsonSerializer.Deserialize<NpcTurnDecision>(
                    aiResponse,
                    JsonOptions);
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException(
                    "The NPC decision could not be converted into a valid C# object.",
                    ex);
            }

            if (decision == null)
            {
                throw new InvalidOperationException(
                    "The AI did not return a valid NPC decision.");
            }

            // Check that the proposed actions comply with game rules.
            ValidateDecision(game, npcPlayer, decision);

            return decision;
        }

        // Generates an AI decision about whether an NPC should
        // continue or stop an active attack.
        public async Task<NpcAttackContinuationDecision>
            GenerateAttackContinuationDecisionAsync(
                Game game,
                BattlePhaseResult latestPhase,
                CancellationToken cancellationToken = default)
        {
            // Validate the supplied game and battle result.
            ArgumentNullException.ThrowIfNull(game);
            ArgumentNullException.ThrowIfNull(latestPhase);

            if (game.Status != GameStatus.InProgress)
            {
                throw new InvalidOperationException(
                    "An inactive game cannot continue an attack.");
            }

            if (game.Players == null ||
                game.Players.Count == 0 ||
                game.Countries == null)
            {
                throw new InvalidOperationException(
                    "The game does not contain valid participants and countries.");
            }

            // This method is only used when a battle can continue.
            if (!game.IsAttackInProgress ||
                latestPhase.IsAttackOver ||
                latestPhase.Outcome != BattleOutcome.Ongoing)
            {
                throw new InvalidOperationException(
                    "There is no ongoing attack requiring an AI decision.");
            }

            // Retrieve the participant who started the active attack.
            string? attackerPlayerId = game.ActiveAttackerPlayerId;

            if (string.IsNullOrWhiteSpace(attackerPlayerId))
            {
                throw new InvalidOperationException(
                    "The active attacking participant could not be identified.");
            }

            // Find the NPC responsible for the active attack.
            var npcPlayer = game.Players.FirstOrDefault(
                player => player.Id == attackerPlayerId);

            if (npcPlayer == null ||
                npcPlayer.Type != PlayerType.NPC ||
                npcPlayer.IsEliminated)
            {
                throw new InvalidOperationException(
                    "The active attacker is not an eligible NPC.");
            }

            // Confirm that the NPC still owns the current turn.
            if (game.CurrentTurnIndex < 0 ||
                game.CurrentTurnIndex >= game.Players.Count ||
                game.Players[game.CurrentTurnIndex].Id != npcPlayer.Id)
            {
                throw new InvalidOperationException(
                    "The active NPC does not own the current turn.");
            }

            // Confirm that the battle result belongs to the active attack.
            if (latestPhase.AttackingCountryId !=
                    game.ActiveAttackingCountryId ||
                latestPhase.DefendingCountryId !=
                    game.ActiveDefendingCountryId)
            {
                throw new InvalidOperationException(
                    "The battle result does not match the active attack.");
            }

            // Retrieve the two countries involved in the battle.
            var attackingCountry = game.Countries.FirstOrDefault(
                country =>
                    country.CountryId == game.ActiveAttackingCountryId);

            var defendingCountry = game.Countries.FirstOrDefault(
                country =>
                    country.CountryId == game.ActiveDefendingCountryId);

            if (attackingCountry == null || defendingCountry == null)
            {
                throw new InvalidOperationException(
                    "An attacking or defending country could not be found.");
            }

            // Verify that ownership is still correct.
            if (attackingCountry.OwnerPlayerId != npcPlayer.Id ||
                defendingCountry.OwnerPlayerId == npcPlayer.Id)
            {
                throw new InvalidOperationException(
                    "The active battle contains invalid country ownership.");
            }

            // Both sides must still have soldiers available.
            if (attackingCountry.Soldiers < 2 ||
                defendingCountry.Soldiers < 1)
            {
                throw new InvalidOperationException(
                    "The battle cannot continue with the current soldier counts.");
            }

            // Calculate the actual result of each corresponding dice pair.
            // The original order must be preserved.
            var diceComparisons = new List<object>();

            for (int i = 0; i < latestPhase.AttackerDice.Count; i++)
            {
                int attackerRoll = latestPhase.AttackerDice[i];
                int defenderRoll = latestPhase.DefenderDice[i];

                string pairResult;

                if (attackerRoll > defenderRoll)
                {
                    pairResult =
                        $"{attackingCountry.CountryName} wins. " +
                        $"{defendingCountry.CountryName} loses one soldier.";
                }
                else if (attackerRoll < defenderRoll)
                {
                    pairResult =
                        $"{defendingCountry.CountryName} wins. " +
                        $"{attackingCountry.CountryName} loses one soldier.";
                }
                else
                {
                    pairResult = "The dice are tied. No soldiers are lost.";
                }

                diceComparisons.Add(new
                {
                    pairNumber = i + 1,
                    attackerRoll,
                    defenderRoll,
                    result = pairResult
                });
            }

            // Prepare the actual results from the most recently resolved phase.
            var battleInformation = new
            {
                npc = npcPlayer.DisplayName,

                roundNumber = game.RoundNumber,

                attackingCountry = new
                {
                    countryId = attackingCountry.CountryId,
                    countryName = attackingCountry.CountryName,
                    remainingSoldiers = attackingCountry.Soldiers
                },

                defendingCountry = new
                {
                    countryId = defendingCountry.CountryId,
                    countryName = defendingCountry.CountryName,
                    remainingSoldiers = defendingCountry.Soldiers
                },

                // Explicitly communicates whether the defender has been defeated.
                defenderHasBeenEliminated =
                    defendingCountry.Soldiers == 0,

                // Indicates whether another battle phase is legally possible.
                battleCanContinue =
                    attackingCountry.Soldiers >= 2 &&
                    defendingCountry.Soldiers >= 1,

                // Soldiers available to fight while retaining one behind.
                availableAttackingSoldiers =
                Math.Max(0, attackingCountry.Soldiers - 1),


                // The exact number of dice pairs available in the next phase.
                nextPhaseDiceCount = Math.Min(
                Math.Max(0, attackingCountry.Soldiers - 1),
                defendingCountry.Soldiers),

                latestBattlePhase = new
                {
                    attackerDice = latestPhase.AttackerDice,
                    defenderDice = latestPhase.DefenderDice,
                    diceComparisons = diceComparisons,
                    attackerLosses = latestPhase.AttackerLosses,
                    defenderLosses = latestPhase.DefenderLosses,
                    outcome = latestPhase.Outcome.ToString()
                }
            };

            // Give the AI clear instructions for making an attack decision.
            const string systemPrompt = """
                You are the strategic battle decision-making AI
                and live battle commentator for Dominara.

                You have TWO responsibilities:

                RESPONSIBILITY 1: BATTLE COMMENTARY

                Describe the actual battle phase using the information
                supplied by the C# game engine.

                - Describe the actual dice comparisons.
                - Explain which side lost soldiers.
                - Mention the remaining soldiers on both sides.
                - Keep the commentary engaging and approximately
                  two or three sentences.
                - Never invent dice rolls or soldier losses.

                RESPONSIBILITY 2: ATTACK CONTINUATION DECISION

                Decide whether the NPC should continue its attack
                or voluntarily stop attacking.

                Consider:
                - The attacker's remaining soldiers.
                - The defender's remaining soldiers.
                - The actual dice results.
                - The losses suffered by both sides.
                - The strategic value of continuing.

                IMPORTANT BATTLE RULES:

                1. A defender is defeated ONLY when its soldier count reaches zero.

                2. A defender with one or more soldiers has NOT been eliminated.

                3. The attacker must retain at least one soldier.

                4. At least TWO soldiers must remain in the attacking country
                   for another battle phase to be possible.

                5. The number of dice pairs in the next phase is determined
                   by the smaller available fighting force.

                6. One available attacking soldier can fight one defender.
                   Therefore, another phase does NOT require two dice.

                7. Use the supplied battleCanContinue and nextPhaseDiceCount
                   values as authoritative information.

                DICE COMPARISON RULES:

                1. Pair attacking die number one with defending die number one.
                2. Pair attacking die number two with defending die number two.
                3. Never reorder, sort or rearrange dice results.
                4. Use the supplied diceComparisons information when
                   explaining the battle.
                5. Never attribute a dice roll to the wrong participant.

                FACTUAL ACCURACY:

                The C# application supplies the authoritative battle information.

                Never invent soldier counts, dice results or battle outcomes.

                Your explanation must accurately describe the actual situation.
                """;

            // Convert the actual battle information into JSON.
            string userPrompt =
                "Evaluate the following actual battle situation and decide " +
                "whether the NPC should continue attacking.\n\n" +
                JsonSerializer.Serialize(battleInformation, JsonOptions);

            // Request a structured decision from Groq.
            string aiResponse =
                await _groqAiService.GetStructuredResponseAsync(
                    systemPrompt,
                    userPrompt,
                    "npc_attack_continuation",
                    NpcAttackContinuationSchema,
                    cancellationToken);

            // Convert the AI response into our C# decision model.
            NpcAttackContinuationDecision? decision;

            try
            {
                decision =
                    JsonSerializer.Deserialize<NpcAttackContinuationDecision>(
                        aiResponse,
                        JsonOptions);
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException(
                    "The AI attack decision could not be converted into a valid C# object.",
                    ex);
            }

            if (decision == null ||
                string.IsNullOrWhiteSpace(decision.Explanation) ||
                string.IsNullOrWhiteSpace(decision.Commentary))
            {
                throw new InvalidOperationException(
                    "The AI did not return complete battle commentary and a continuation decision.");
            }
            // Do not allow an NPC to continue if another phase is illegal.
            if (decision.ContinueAttack &&
                (!battleInformation.battleCanContinue ||
                 battleInformation.defenderHasBeenEliminated))
            {
                throw new InvalidOperationException(
                    "The NPC cannot continue this attack with the remaining soldiers.");
            }

            return decision;
        }

        // Checks the AI's proposed actions before they reach the game engine.
        private static void ValidateDecision(
            Game game,
            GamePlayer npcPlayer,
            NpcTurnDecision decision)
        {
            if (decision.ReinforcementAllocations == null ||
                decision.SoldierTransfers == null)
            {
                throw new InvalidOperationException(
                    "The NPC returned missing allocation or transfer information.");
            }

            if (string.IsNullOrWhiteSpace(decision.ReinforcementReason) ||
                string.IsNullOrWhiteSpace(decision.TransferReason) ||
                string.IsNullOrWhiteSpace(decision.AttackReason))
            {
                throw new InvalidOperationException(
                    "The NPC must provide explanations for its decisions.");
            }

            var ownedCountries = game.Countries
                .Where(country =>
                    country.OwnerPlayerId == npcPlayer.Id)
                .ToDictionary(country => country.CountryId);

            // Validate reinforcement allocations.
            var allocationIds = new HashSet<string>(
                StringComparer.Ordinal);

            long totalAllocated = 0;

            foreach (var allocation in decision.ReinforcementAllocations)
            {
                if (string.IsNullOrWhiteSpace(allocation.CountryId) ||
                    allocation.Soldiers < 0)
                {
                    throw new InvalidOperationException(
                        "The NPC proposed an invalid reinforcement allocation.");
                }

                if (!ownedCountries.ContainsKey(allocation.CountryId))
                {
                    throw new InvalidOperationException(
                        "The NPC attempted to allocate soldiers to a country it does not own.");
                }

                if (!allocationIds.Add(allocation.CountryId))
                {
                    throw new InvalidOperationException(
                        "The NPC allocated reinforcements to the same country more than once.");
                }

                totalAllocated += allocation.Soldiers;
            }

            if (totalAllocated != npcPlayer.PendingReinforcements)
            {
                throw new InvalidOperationException(
                    "The NPC reinforcement allocation does not equal its pending reinforcement amount.");
            }

            // Keep track of soldier counts while simulating proposed actions.
            var simulatedSoldiers = ownedCountries.ToDictionary(
                entry => entry.Key,
                entry => entry.Value.Soldiers);

            // Apply proposed reinforcements to the simulated soldier counts.
            // Reinforcements must be considered before transfers and attacks.
            foreach (var allocation in decision.ReinforcementAllocations)
            {
                simulatedSoldiers[allocation.CountryId] = checked(
                    simulatedSoldiers[allocation.CountryId] +
                    allocation.Soldiers);
            }

            // Validate transfers in the order proposed by the AI.
            foreach (var transfer in decision.SoldierTransfers)
            {
                if (string.IsNullOrWhiteSpace(transfer.FromCountryId) ||
                    string.IsNullOrWhiteSpace(transfer.ToCountryId) ||
                    transfer.Soldiers <= 0)
                {
                    throw new InvalidOperationException(
                        "The NPC proposed an invalid soldier transfer.");
                }

                if (transfer.FromCountryId == transfer.ToCountryId)
                {
                    throw new InvalidOperationException(
                        "Soldiers cannot be transferred to the same country.");
                }

                if (!simulatedSoldiers.ContainsKey(transfer.FromCountryId) ||
                    !simulatedSoldiers.ContainsKey(transfer.ToCountryId))
                {
                    throw new InvalidOperationException(
                        "The NPC attempted to transfer soldiers between countries it does not own.");
                }

                int sourceSoldiers =
                    simulatedSoldiers[transfer.FromCountryId];

                if (sourceSoldiers - transfer.Soldiers < 1)
                {
                    throw new InvalidOperationException(
                        "A soldier transfer would leave the source country without its required soldier.");
                }

                simulatedSoldiers[transfer.FromCountryId] -=
                    transfer.Soldiers;

                simulatedSoldiers[transfer.ToCountryId] = checked(
                    simulatedSoldiers[transfer.ToCountryId] +
                    transfer.Soldiers);
            }

            // An NPC that has already attacked cannot launch another attack.
            if (npcPlayer.HasAttackedThisTurn && decision.ShouldAttack)
            {
                throw new InvalidOperationException(
                    "The NPC has already used its attack this turn.");
            }

            if (decision.ShouldAttack)
            {
                // Check that the selected attacking country belongs to the NPC.
                if (!simulatedSoldiers.TryGetValue(
                    decision.AttackingCountryId,
                    out int availableAttackSoldiers))
                {
                    throw new InvalidOperationException(
                        "The selected attacking country is not owned by the NPC.");
                }

                // The attacking country must have at least two soldiers.
                if (availableAttackSoldiers < 2)
                {
                    throw new InvalidOperationException(
                        "The selected attacking country does not have enough soldiers.");
                }

                // Verify that the selected target exists.
                var targetCountry = game.Countries.FirstOrDefault(
                    country =>
                        country.CountryId == decision.TargetCountryId);

                if (targetCountry == null)
                {
                    throw new InvalidOperationException(
                        "The selected target country does not exist.");
                }

                // The target must belong to an opponent and have defenders.
                if (targetCountry.OwnerPlayerId == npcPlayer.Id ||
                    targetCountry.Soldiers < 1)
                {
                    throw new InvalidOperationException(
                        "The selected target is not a valid enemy country.");
                }
            }
            else
            {
                // An NPC that skips must not provide attack country IDs.
                if (!string.IsNullOrWhiteSpace(decision.AttackingCountryId) ||
                    !string.IsNullOrWhiteSpace(decision.TargetCountryId))
                {
                    throw new InvalidOperationException(
                        "The NPC selected attack countries despite deciding to skip.");
                }
            }
        }
    }
}
