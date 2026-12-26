using Dominara.Models;
using Dominara.Repositories;
using MongoDB.Bson;

namespace Dominara.Services
{
    public class NpcSimulationService
    {
        private readonly GameRepository _gameRepository;
        private readonly GameEventRepository _gameEventRepository;
        private readonly NpcTurnService _npcTurnService;

        // Provides the repositories and NPC execution service.
        public NpcSimulationService(
            GameRepository gameRepository,
            GameEventRepository gameEventRepository,
            NpcTurnService npcTurnService)
        {
            _gameRepository = gameRepository;
            _gameEventRepository = gameEventRepository;
            _npcTurnService = npcTurnService;
        }

        // Processes one NPC simulation step and returns the updated game state.
        public async Task<NpcSimulationResult> ProcessNextNpcTurnAsync(
            ObjectId gameId,
            CancellationToken cancellationToken = default)
        {
            // Retrieve the latest saved game.
            var game = await _gameRepository.GetByIdAsync(gameId);

            if (game == null)
            {
                throw new InvalidOperationException(
                    "The requested game could not be found.");
            }

            // Check whether the game is still active.
            if (game.Status == GameStatus.Completed)
            {
                return new NpcSimulationResult
                {
                    Game = game,
                    ProcessedNpcTurn = false,
                    IsHumanTurn = false,
                    IsGameCompleted = true,
                    StepType = "GameCompleted",
                    Message = "The game has already been completed."
                };
            }

            if (game.Status != GameStatus.InProgress)
            {
                throw new InvalidOperationException(
                    "NPC simulation cannot run for a game that is not active.");
            }

            // Validate the participant information.
            if (game.Players == null || game.Players.Count == 0)
            {
                throw new InvalidOperationException(
                    "The game does not contain any participants.");
            }

            if (game.CurrentTurnIndex < 0 ||
                game.CurrentTurnIndex >= game.Players.Count)
            {
                throw new InvalidOperationException(
                    "The current participant information is invalid.");
            }

            // Identify the participant whose turn is active.
            var currentPlayer = game.Players[game.CurrentTurnIndex];

            // Resolve one phase if an attack is already active. Do this before
            // considering another NPC plan or returning for a human turn.
            if (game.IsAttackInProgress)
            {
                string processedNpcId =
                    game.ActiveAttackerPlayerId ?? currentPlayer.Id;

                var attackingNpc = game.Players.FirstOrDefault(
                    player => player.Id == processedNpcId);

                string processedNpcName =
                    attackingNpc?.DisplayName ?? currentPlayer.DisplayName;

                cancellationToken.ThrowIfCancellationRequested();

                int lastSequenceBeforeStep =
                    await GetLatestEventSequenceAsync(gameId);

                // This method resolves exactly one phase and records its events.
                var updatedGame =
                    await _npcTurnService.ProcessNextNpcBattlePhaseAsync(
                        gameId,
                        cancellationToken);

                var newEvents = await GetEventsCreatedDuringStepAsync(
                    gameId,
                    lastSequenceBeforeStep);

                bool processedBattlePhase = newEvents.Any(
                    gameEvent =>
                        gameEvent.EventType == GameEventType.BattleResolved);

                bool gameCompleted =
                    updatedGame.Status == GameStatus.Completed;

                bool humanTurn =
                    IsHumanTurn(updatedGame, gameCompleted);

                return new NpcSimulationResult
                {
                    Game = updatedGame,
                    ProcessedNpcTurn = false,
                    ProcessedNpcPlayerId = processedNpcId,
                    ProcessedNpcDisplayName = processedNpcName,
                    ProcessedBattlePhase = processedBattlePhase,
                    AttackStillInProgress = updatedGame.IsAttackInProgress,
                    StepType = processedBattlePhase
                        ? "BattlePhaseResolved"
                        : "AttackStopped",
                    NewEvents = newEvents,
                    IsHumanTurn = humanTurn,
                    IsGameCompleted = gameCompleted,
                    Message = CreateBattleStepMessage(
                        processedNpcName,
                        processedBattlePhase,
                        updatedGame.IsAttackInProgress,
                        humanTurn,
                        gameCompleted)
                };
            }

            // The game should never attempt to process an eliminated player.
            if (currentPlayer.IsEliminated)
            {
                throw new InvalidOperationException(
                    "The current participant has been eliminated. " +
                    "The turn manager must advance to an eligible participant.");
            }

            // Stop the simulation when the human participant receives the turn.
            if (currentPlayer.Type == PlayerType.Human)
            {
                return new NpcSimulationResult
                {
                    Game = game,
                    ProcessedNpcTurn = false,
                    IsHumanTurn = true,
                    IsGameCompleted = false,
                    StepType = "HumanTurn",
                    Message = "NPC simulation stopped. It is now the human player's turn."
                };
            }

            // Ensure that the current participant is an NPC.
            if (currentPlayer.Type != PlayerType.NPC)
            {
                throw new InvalidOperationException(
                    "The current participant type is not supported.");
            }

            // Remember which NPC is being processed.
            string processedPlayerId = currentPlayer.Id;
            string processedPlayerName = currentPlayer.DisplayName;

            cancellationToken.ThrowIfCancellationRequested();

            int sequenceBeforeNpcTurn =
                await GetLatestEventSequenceAsync(gameId);

            // Execute the NPC's strategic decision.
            var updatedNpcGame = await _npcTurnService.ExecuteNpcTurnAsync(
                gameId);

            var npcTurnEvents = await GetEventsCreatedDuringStepAsync(
                gameId,
                sequenceBeforeNpcTurn);

            // Return immediately after an attack is declared. The next request
            // will resolve exactly one battle phase.
            bool attackStarted =
                !game.IsAttackInProgress && updatedNpcGame.IsAttackInProgress;

            bool npcGameCompleted =
                updatedNpcGame.Status == GameStatus.Completed;

            bool nextIsHumanTurn =
                IsHumanTurn(updatedNpcGame, npcGameCompleted);

            return new NpcSimulationResult
            {
                Game = updatedNpcGame,
                ProcessedNpcTurn = true,
                ProcessedNpcPlayerId = processedPlayerId,
                ProcessedNpcDisplayName = processedPlayerName,
                AttackStarted = attackStarted,
                AttackStillInProgress = updatedNpcGame.IsAttackInProgress,
                StepType = attackStarted
                    ? "AttackStarted"
                    : "NpcTurnCompleted",
                NewEvents = npcTurnEvents,
                IsHumanTurn = nextIsHumanTurn,
                IsGameCompleted = npcGameCompleted,
                Message = CreateNpcTurnMessage(
                    processedPlayerName,
                    attackStarted,
                    nextIsHumanTurn,
                    npcGameCompleted)
            };
        }

        // Reads the current event sequence before a simulation step begins.
        private async Task<int> GetLatestEventSequenceAsync(ObjectId gameId)
        {
            var latestEvent =
                await _gameEventRepository.GetLatestAsync(gameId);

            return latestEvent?.SequenceNumber ?? 0;
        }

        // Returns every event written after the step's starting sequence.
        // The upper bound keeps events from a later request out of this result.
        private async Task<List<GameEvent>> GetEventsCreatedDuringStepAsync(
            ObjectId gameId,
            int lastSequenceBeforeStep)
        {
            var latestEvent =
                await _gameEventRepository.GetLatestAsync(gameId);

            int lastSequenceAfterStep =
                latestEvent?.SequenceNumber ?? lastSequenceBeforeStep;

            if (lastSequenceAfterStep <= lastSequenceBeforeStep)
            {
                return new List<GameEvent>();
            }

            var allGameEvents =
                await _gameEventRepository.GetByGameIdAsync(gameId);

            return allGameEvents
                .Where(gameEvent =>
                    gameEvent.SequenceNumber > lastSequenceBeforeStep &&
                    gameEvent.SequenceNumber <= lastSequenceAfterStep)
                .ToList();
        }

        // Checks whether the updated game is ready for the human player's turn.
        private static bool IsHumanTurn(Game game, bool gameCompleted)
        {
            if (gameCompleted)
            {
                return false;
            }

            if (game.CurrentTurnIndex < 0 ||
                game.CurrentTurnIndex >= game.Players.Count)
            {
                throw new InvalidOperationException(
                    "The updated turn information is invalid.");
            }

            var nextPlayer = game.Players[game.CurrentTurnIndex];

            return nextPlayer.Type == PlayerType.Human &&
                !nextPlayer.IsEliminated;
        }

        // Creates a message for a strategic NPC turn step.
        private static string CreateNpcTurnMessage(
            string npcName,
            bool attackStarted,
            bool humanTurn,
            bool gameCompleted)
        {
            if (gameCompleted)
            {
                return "The game has ended.";
            }

            if (attackStarted)
            {
                return $"{npcName} declared an attack. " +
                    "The next simulation step will resolve one battle phase.";
            }

            if (humanTurn)
            {
                return $"{npcName} completed their turn. " +
                    "It is now the human player's turn.";
            }

            return $"{npcName} completed their turn. " +
                "Another NPC is ready to play.";
        }

        // Creates a message for a single battle phase step.
        private static string CreateBattleStepMessage(
            string npcName,
            bool processedBattlePhase,
            bool attackStillInProgress,
            bool humanTurn,
            bool gameCompleted)
        {
            if (!processedBattlePhase)
            {
                return $"{npcName}'s attack was stopped after reaching " +
                    "the maximum number of battle phases.";
            }

            if (gameCompleted)
            {
                return "One battle phase was resolved, and the game has ended.";
            }

            if (humanTurn)
            {
                return "One battle phase was resolved. The NPC's attack has " +
                    "ended, and it is now the human player's turn.";
            }

            if (!attackStillInProgress)
            {
                return "One battle phase was resolved, and the NPC's attack ended.";
            }

            return $"One battle phase was resolved for {npcName}. " +
                "The attack is still in progress.";
        }
    }
}
