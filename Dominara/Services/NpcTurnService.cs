
using Dominara.Models;
using Dominara.Repositories;
using MongoDB.Bson;

namespace Dominara.Services
{
    public class NpcTurnService
    {
        private readonly GameRepository _gameRepository;
        private readonly GameEventRepository _gameEventRepository;
        private readonly NpcStrategyService _npcStrategyService;
        private readonly BattleCommentaryService _battleCommentaryService;
        private readonly SoldierTransferService _soldierTransferService;
        private readonly BattleService _battleService;
        private readonly GameService _gameService;

        public NpcTurnService(
            GameRepository gameRepository,
            GameEventRepository gameEventRepository,
            NpcStrategyService npcStrategyService,
            SoldierTransferService soldierTransferService,
            BattleService battleService,
            GameService gameService,
            BattleCommentaryService battleCommentaryService)
        {
            _gameRepository = gameRepository;
            _gameEventRepository = gameEventRepository;
            _npcStrategyService = npcStrategyService;
            _soldierTransferService = soldierTransferService;
            _battleService = battleService;
            _gameService = gameService;
            _battleCommentaryService = battleCommentaryService;
        }

        // Generates and executes the strategic plan for the current NPC.
        public async Task<Game> ExecuteNpcTurnAsync(ObjectId gameId)
        {
            var game = await _gameRepository.GetByIdAsync(gameId);

            if (game == null)
            {
                throw new InvalidOperationException(
                    "The requested game could not be found.");
            }

            if (game.Status != GameStatus.InProgress)
            {
                throw new InvalidOperationException(
                    "NPC turns cannot be executed in an inactive game.");
            }

            if (game.CurrentTurnIndex < 0 ||
                game.CurrentTurnIndex >= game.Players.Count)
            {
                throw new InvalidOperationException(
                    "The current turn information is invalid.");
            }

            var npcPlayer = game.Players[game.CurrentTurnIndex];

            if (npcPlayer.Type != PlayerType.NPC)
            {
                throw new InvalidOperationException(
                    "The current participant is not an NPC.");
            }

            if (npcPlayer.IsEliminated)
            {
                throw new InvalidOperationException(
                    "An eliminated NPC cannot execute a turn.");
            }

            if (game.IsAttackInProgress)
            {
                throw new InvalidOperationException(
                    "The NPC already has an active attack.");
            }

            // Ask the AI to evaluate the board and prepare a strategic plan.
            NpcTurnDecision decision =
                await _npcStrategyService.GenerateTurnDecisionAsync(
                    game,
                    npcPlayer.Id);

            // Allocate reinforcements through GameService.
            if (npcPlayer.PendingReinforcements > 0)
            {
                var allocations = decision.ReinforcementAllocations
                    .ToDictionary(
                        allocation => allocation.CountryId,
                        allocation => allocation.Soldiers);

                game = await _gameService.AllocateReinforcementsAsync(
                    game.Id,
                    npcPlayer.Id,
                    allocations);

                npcPlayer = game.Players.Single(
                    player => player.Id == npcPlayer.Id);
            }

            // Execute the soldier transfers proposed by the AI.
            foreach (var transfer in decision.SoldierTransfers)
            {
                _soldierTransferService.TransferSoldiers(
                    game,
                    npcPlayer.Id,
                    transfer.FromCountryId,
                    transfer.ToCountryId,
                    transfer.Soldiers);
            }

            string decisionDescription;

            // Start an attack if the NPC selected a target.
            if (decision.ShouldAttack)
            {
                _battleService.StartAttack(
                    game,
                    npcPlayer.Id,
                    decision.AttackingCountryId,
                    decision.TargetCountryId);

                var attackingCountry = game.Countries.First(
                    country =>
                        country.CountryId == decision.AttackingCountryId);

                var defendingCountry = game.Countries.First(
                    country =>
                        country.CountryId == decision.TargetCountryId);

                decisionDescription =
                    $"{npcPlayer.DisplayName} decided to attack " +
                    $"{defendingCountry.CountryName} using " +
                    $"{attackingCountry.CountryName}.";
            }
            else
            {
                decisionDescription =
                    $"{npcPlayer.DisplayName} decided to skip their turn.";
            }

            game.UpdatedAt = DateTime.UtcNow;

            bool updated = await _gameRepository.UpdateAsync(game);

            if (!updated)
            {
                throw new InvalidOperationException(
                    "The NPC game state could not be saved.");
            }

            // Retrieve the latest event number.
            var latestEvent =
                await _gameEventRepository.GetLatestAsync(gameId);

            int nextSequenceNumber =
                latestEvent == null
                    ? 1
                    : latestEvent.SequenceNumber + 1;

            // Prepare reinforcement allocation history.
            var allocationDetails = new BsonArray();

            foreach (var allocation in decision.ReinforcementAllocations)
            {
                allocationDetails.Add(new BsonDocument
                {
                    { "countryId", allocation.CountryId },
                    { "soldiers", allocation.Soldiers }
                });
            }

            // Prepare soldier transfer history.
            var transferDetails = new BsonArray();

            foreach (var transfer in decision.SoldierTransfers)
            {
                transferDetails.Add(new BsonDocument
                {
                    { "fromCountryId", transfer.FromCountryId },
                    { "toCountryId", transfer.ToCountryId },
                    { "soldiers", transfer.Soldiers }
                });
            }

            // Record the NPC's decision and reasons.
            await _gameEventRepository.CreateAsync(new GameEvent
            {
                GameId = game.Id,
                SequenceNumber = nextSequenceNumber,
                EventType = GameEventType.NpcDecisionMade,
                RoundNumber = game.RoundNumber,
                ActorPlayerId = npcPlayer.Id,
                Description =
                    decisionDescription + " " + decision.AttackReason,
                Details = new BsonDocument
                {
                    { "playerId", npcPlayer.Id },
                    { "shouldAttack", decision.ShouldAttack },
                    { "attackingCountryId", decision.AttackingCountryId },
                    { "targetCountryId", decision.TargetCountryId },
                    { "reinforcementReason", decision.ReinforcementReason },
                    { "transferReason", decision.TransferReason },
                    { "attackReason", decision.AttackReason },
                    { "reinforcementAllocations", allocationDetails },
                    { "soldierTransfers", transferDetails }
                },
                CreatedAt = DateTime.UtcNow
            });

            // If the NPC skips, advance to the next participant.
            if (!decision.ShouldAttack)
            {
                return await _gameService.AdvanceTurnAsync(
                    game.Id,
                    npcPlayer.Id);
            }

            return game;
        }

        // Resolves an NPC attack until it ends or the NPC stops.
        // Retained for existing simulations and tests.
        public async Task<Game> ResolveNpcAttackAsync(
            ObjectId gameId,
            CancellationToken cancellationToken = default)
        {
            var game = await _gameRepository.GetByIdAsync(gameId);

            if (game == null)
            {
                throw new InvalidOperationException(
                    "The requested game could not be found.");
            }

            if (!game.IsAttackInProgress)
            {
                throw new InvalidOperationException(
                    "There is no active NPC attack to resolve.");
            }

            while (game.IsAttackInProgress)
            {
                cancellationToken.ThrowIfCancellationRequested();

                game = await ProcessNextNpcBattlePhaseAsync(
                    gameId,
                    cancellationToken);
            }

            return game;
        }

        // Processes exactly one phase of an NPC battle.
        public async Task<Game> ProcessNextNpcBattlePhaseAsync(
            ObjectId gameId,
            CancellationToken cancellationToken = default)
        {
            var game = await _gameRepository.GetByIdAsync(gameId);

            if (game == null)
            {
                throw new InvalidOperationException(
                    "The requested game could not be found.");
            }

            if (game.Status != GameStatus.InProgress)
            {
                throw new InvalidOperationException(
                    "The game is no longer active.");
            }

            if (!game.IsAttackInProgress ||
                string.IsNullOrWhiteSpace(game.ActiveAttackerPlayerId))
            {
                throw new InvalidOperationException(
                    "There is no active NPC attack to resolve.");
            }

            string npcPlayerId = game.ActiveAttackerPlayerId;

            var npcPlayer = game.Players.FirstOrDefault(
                player => player.Id == npcPlayerId);

            if (npcPlayer == null ||
                npcPlayer.Type != PlayerType.NPC ||
                npcPlayer.IsEliminated)
            {
                throw new InvalidOperationException(
                    "The active attacker is not an eligible NPC.");
            }

            if (game.CurrentTurnIndex < 0 ||
                game.CurrentTurnIndex >= game.Players.Count ||
                game.Players[game.CurrentTurnIndex].Id != npcPlayerId)
            {
                throw new InvalidOperationException(
                    "The active NPC does not own the current turn.");
            }

            cancellationToken.ThrowIfCancellationRequested();

            // Prevent an unusually long attack from continuing indefinitely.
            const int MaximumBattlePhases = 50;

            if (game.ActiveBattlePhaseNumber >= MaximumBattlePhases)
            {
                _battleService.StopAttack(game, npcPlayerId);

                game.UpdatedAt = DateTime.UtcNow;

                bool attackCleared =
                    await _gameRepository.UpdateAsync(game);

                if (!attackCleared)
                {
                    throw new InvalidOperationException(
                        "The attack could not be stopped safely.");
                }

                var latestEvent =
                    await _gameEventRepository.GetLatestAsync(gameId);

                int nextSequenceNumber =
                    latestEvent == null
                        ? 1
                        : latestEvent.SequenceNumber + 1;

                await _gameEventRepository.CreateAsync(new GameEvent
                {
                    GameId = game.Id,
                    SequenceNumber = nextSequenceNumber,
                    EventType = GameEventType.NpcDecisionMade,
                    RoundNumber = game.RoundNumber,
                    ActorPlayerId = npcPlayerId,
                    Description =
                        $"{npcPlayer.DisplayName}'s attack was stopped after " +
                        "reaching the maximum number of battle phases.",
                    Details = new BsonDocument
                    {
                        { "decisionType", "SafetyStop" },
                        { "maximumBattlePhases", MaximumBattlePhases }
                    },
                    CreatedAt = DateTime.UtcNow
                });

                return await _gameService.AdvanceTurnAsync(
                    game.Id,
                    npcPlayerId);
            }

            // Resolve exactly one battle phase using the C# battle engine.
            BattlePhaseResult battlePhase =
                _battleService.ResolveBattlePhase(game);

            int phaseNumber = game.ActiveBattlePhaseNumber;

            // Retrieve the countries after soldier losses have been applied.
            var attackingCountry = game.Countries.First(
                country =>
                    country.CountryId == battlePhase.AttackingCountryId);

            var defendingCountry = game.Countries.First(
                country =>
                    country.CountryId == battlePhase.DefendingCountryId);

            // Save the actual battle results before generating commentary.
            game.UpdatedAt = DateTime.UtcNow;

            bool updated = await _gameRepository.UpdateAsync(game);

            if (!updated)
            {
                throw new InvalidOperationException(
                    "The battle results could not be saved.");
            }

            string commentary;
            string commentarySource = "CSharp";
            string decisionSource = "NotRequired";

            NpcAttackContinuationDecision? continuationDecision = null;

            // Always generate factual commentary through the C# service.
            commentary =
                await _battleCommentaryService.GenerateCommentaryAsync(
                    game,
                    battlePhase,
                    cancellationToken);

            // Ask Groq for a strategic decision only if the battle continues.
            if (battlePhase.Outcome == BattleOutcome.Ongoing)
            {
                try
                {
                    continuationDecision =
                        await _npcStrategyService
                            .GenerateAttackContinuationDecisionAsync(
                                game,
                                battlePhase,
                                cancellationToken);

                    decisionSource = "Groq";
                }
                catch (Exception ex) when (
                    ex is not OperationCanceledException)
                {
                    // If AI is unavailable, stop safely rather than
                    // continuing without a strategic evaluation.
                    continuationDecision =
                        new NpcAttackContinuationDecision
                        {
                            ContinueAttack = false,
                            Explanation =
                                "The AI service was unavailable. " +
                                "The NPC stopped attacking to avoid " +
                                "continuing without a strategic evaluation."
                        };

                    decisionSource = "Fallback";
                }
            }

            // Save dice values as MongoDB arrays.
            var attackerDice = new BsonArray(
                battlePhase.AttackerDice.Select(
                    roll => (BsonValue)new BsonInt32(roll)));

            var defenderDice = new BsonArray(
                battlePhase.DefenderDice.Select(
                    roll => (BsonValue)new BsonInt32(roll)));

            // Record this battle phase and its verified commentary.
            var latestBattleEvent =
                await _gameEventRepository.GetLatestAsync(gameId);

            int battleSequenceNumber =
                latestBattleEvent == null
                    ? 1
                    : latestBattleEvent.SequenceNumber + 1;

            await _gameEventRepository.CreateAsync(new GameEvent
            {
                GameId = game.Id,
                SequenceNumber = battleSequenceNumber,
                EventType = GameEventType.BattleResolved,
                RoundNumber = game.RoundNumber,
                ActorPlayerId = npcPlayerId,
                Description = commentary,
                Details = new BsonDocument
                {
                    { "phaseNumber", phaseNumber },
                    { "attackingCountryId", attackingCountry.CountryId },
                    { "defendingCountryId", defendingCountry.CountryId },
                    { "attackerDice", attackerDice },
                    { "defenderDice", defenderDice },
                    { "attackerLosses", battlePhase.AttackerLosses },
                    { "defenderLosses", battlePhase.DefenderLosses },
                    { "attackerSoldiersRemaining", attackingCountry.Soldiers },
                    { "defenderSoldiersRemaining", defendingCountry.Soldiers },
                    { "battleOutcome", battlePhase.Outcome.ToString() },
                    { "commentary", commentary },
                    { "commentarySource", commentarySource },
                    { "decisionSource", decisionSource }
                },
                CreatedAt = DateTime.UtcNow
            });

            // If the defender has been defeated, complete the conquest.
            if (battlePhase.Outcome == BattleOutcome.DefenderDefeated)
            {
                int additionalSoldiersToTransfer =
                    Math.Max(0, attackingCountry.Soldiers - 1);

                var conqueredGame =
                    await _gameService.CompleteConquestAsync(
                        game.Id,
                        npcPlayerId,
                        attackingCountry.CountryId,
                        defendingCountry.CountryId,
                        additionalSoldiersToTransfer);

                if (conqueredGame.Status == GameStatus.Completed)
                {
                    return conqueredGame;
                }

                return await _gameService.AdvanceTurnAsync(
                    game.Id,
                    npcPlayerId);
            }

            // The battle service automatically stops an attacker
            // who has only one soldier remaining.
            if (battlePhase.Outcome == BattleOutcome.AttackerStopped)
            {
                return await _gameService.AdvanceTurnAsync(
                    game.Id,
                    npcPlayerId);
            }

            if (continuationDecision == null)
            {
                throw new InvalidOperationException(
                    "No NPC attack continuation decision was available.");
            }

            // Never use Groq's free-text explanation as factual reporting.
            // Construct the explanation using the actual game state.
            string decisionExplanation =
                BuildAuthoritativeDecisionExplanation(
                    attackingCountry.CountryName,
                    defendingCountry.CountryName,
                    attackingCountry.Soldiers,
                    defendingCountry.Soldiers,
                    continuationDecision.ContinueAttack,
                    phaseNumber);

            var latestDecisionEvent =
                await _gameEventRepository.GetLatestAsync(gameId);

            int decisionSequenceNumber =
                latestDecisionEvent == null
                    ? 1
                    : latestDecisionEvent.SequenceNumber + 1;

            // Record the NPC's continuation decision.
            await _gameEventRepository.CreateAsync(new GameEvent
            {
                GameId = game.Id,
                SequenceNumber = decisionSequenceNumber,
                EventType = GameEventType.NpcDecisionMade,
                RoundNumber = game.RoundNumber,
                ActorPlayerId = npcPlayerId,
                Description =
                    continuationDecision.ContinueAttack
                        ? $"{npcPlayer.DisplayName} decided to continue attacking. " +
                          decisionExplanation
                        : $"{npcPlayer.DisplayName} decided to stop attacking. " +
                          decisionExplanation,
                Details = new BsonDocument
                {
                    { "decisionType", "AttackContinuation" },
                    { "continueAttack", continuationDecision.ContinueAttack },
                    { "explanation", decisionExplanation },
                    { "aiExplanation", continuationDecision.Explanation ?? string.Empty },
                    { "decisionSource", decisionSource },
                    { "attackingCountryId", attackingCountry.CountryId },
                    { "defendingCountryId", defendingCountry.CountryId },
                    { "attackerSoldiersRemaining", attackingCountry.Soldiers },
                    { "defenderSoldiersRemaining", defendingCountry.Soldiers },
                    { "phaseNumber", phaseNumber }
                },
                CreatedAt = DateTime.UtcNow
            });

            // If the AI decides to stop, clear the attack and advance the turn.
            if (!continuationDecision.ContinueAttack)
            {
                _battleService.StopAttack(game, npcPlayerId);

                game.UpdatedAt = DateTime.UtcNow;

                bool attackStopped =
                    await _gameRepository.UpdateAsync(game);

                if (!attackStopped)
                {
                    throw new InvalidOperationException(
                        "The stopped attack could not be saved.");
                }

                return await _gameService.AdvanceTurnAsync(
                    game.Id,
                    npcPlayerId);
            }

            // The NPC decided to continue.
            // Return after this one phase so it can be displayed.
            return game;
        }

        // Builds a factual explanation from authoritative C# values.
        private static string BuildAuthoritativeDecisionExplanation(
            string attackingCountryName,
            string defendingCountryName,
            int attackerSoldiers,
            int defenderSoldiers,
            bool continueAttack,
            int phaseNumber)
        {
            string soldierInformation =
                $"After battle phase {phaseNumber}, " +
                $"{attackingCountryName} has {attackerSoldiers} soldiers " +
                $"remaining and {defendingCountryName} has " +
                $"{defenderSoldiers} soldiers remaining.";

            if (continueAttack)
            {
                int nextDiceCount = Math.Min(
                    attackerSoldiers - 1,
                    defenderSoldiers);

                return soldierInformation +
                    $" The NPC chose to continue. Another phase is legally " +
                    $"possible with {nextDiceCount} dice pair(s), while " +
                    "retaining at least one soldier in the attacking country.";
            }

            return soldierInformation +
                " The NPC chose to stop the attack voluntarily and preserve " +
                "its remaining soldiers.";
        }
    }
}
