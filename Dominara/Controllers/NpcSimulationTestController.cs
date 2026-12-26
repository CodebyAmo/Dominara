
using Dominara.Models;
using Dominara.Repositories;
using Dominara.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;

namespace Dominara.Controllers
{
    // Temporary development-only endpoints for testing NPC simulation.
    public class NpcSimulationTestController : Controller
    {
        private readonly IWebHostEnvironment _environment;
        private readonly CountryRepository _countryRepository;
        private readonly GameRepository _gameRepository;
        private readonly GameEventRepository _gameEventRepository;
        private readonly GameService _gameService;
        private readonly NpcSimulationService _npcSimulationService;
        private readonly BattleService _battleService;

        public NpcSimulationTestController(
            IWebHostEnvironment environment,
            CountryRepository countryRepository,
            GameRepository gameRepository,
            GameEventRepository gameEventRepository,
            GameService gameService,
            NpcSimulationService npcSimulationService,
            BattleService battleService)
        {
            _environment = environment;
            _countryRepository = countryRepository;
            _gameRepository = gameRepository;
            _gameEventRepository = gameEventRepository;
            _gameService = gameService;
            _npcSimulationService = npcSimulationService;
            _battleService = battleService;
        }

        // Creates a normal NPC simulation test.
        [HttpGet]
        public async Task<IActionResult> Start()
        {
            if (!_environment.IsDevelopment())
            {
                return NotFound();
            }

            try
            {
                var countries =
                    await _countryRepository.GetActiveCountriesAsync();

                if (countries.Count < 10)
                {
                    return BadRequest(
                        "At least ten active countries are required.");
                }

                var game = await _gameService.CreateGameAsync(
                    "TEST_NPC_SIMULATION_STEP",
                    "NPC Step Tester",
                    countries[0].Id);

                var humanPlayer = game.Players.Single(
                    player => player.Type == PlayerType.Human);

                int humanIndex = game.Players.FindIndex(
                    player => player.Id == humanPlayer.Id);

                int npcIndex =
                    (humanIndex + game.Players.Count - 1) %
                    game.Players.Count;

                var npc = game.Players[npcIndex];

                if (npc.Type != PlayerType.NPC || npc.IsEliminated)
                {
                    return BadRequest(
                        "Could not identify an eligible NPC.");
                }

                game.RoundNumber = 2;
                game.CurrentTurnIndex = npcIndex;

                npc.PendingReinforcements = 2;
                npc.LastReinforcementRound = 2;
                npc.HasAttackedThisTurn = false;

                var npcCountry = game.Countries.SingleOrDefault(
                    country => country.OwnerPlayerId == npc.Id);

                var humanCountry = game.Countries.SingleOrDefault(
                    country => country.OwnerPlayerId == humanPlayer.Id);

                if (npcCountry == null || humanCountry == null)
                {
                    return BadRequest(
                        "Could not find the NPC and human countries.");
                }

                npcCountry.Soldiers = 20;
                humanCountry.Soldiers = 100;

                foreach (var enemyCountry in game.Countries.Where(
                    country =>
                        country.OwnerPlayerId != npc.Id &&
                        country.OwnerPlayerId != humanPlayer.Id))
                {
                    enemyCountry.Soldiers = 1;
                }

                bool gameUpdated =
                    await _gameRepository.UpdateAsync(game);

                if (!gameUpdated)
                {
                    return StatusCode(
                        500,
                        "Could not save the prepared NPC test game.");
                }

                var result =
                    await _npcSimulationService.ProcessNextNpcTurnAsync(
                        game.Id,
                        HttpContext.RequestAborted);

                return await CreateStepResponseAsync(
                    result,
                    npc.DisplayName,
                    humanPlayer.DisplayName);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = ex.Message });
            }
        }

        // Creates a difficult battle to test whether an NPC
        // recognises when continuing an attack is too risky.
        [HttpGet]
        public async Task<IActionResult> StartUnfavourableBattle()
        {
            if (!_environment.IsDevelopment())
            {
                return NotFound();
            }

            try
            {
                var countries =
                    await _countryRepository.GetActiveCountriesAsync();

                if (countries.Count < 10)
                {
                    return BadRequest(
                        "At least ten active countries are required.");
                }

                var game = await _gameService.CreateGameAsync(
                    "TEST_NPC_UNFAVOURABLE_BATTLE",
                    "NPC Battle Decision Tester",
                    countries[0].Id);

                var humanPlayer = game.Players.Single(
                    player => player.Type == PlayerType.Human);

                int humanIndex = game.Players.FindIndex(
                    player => player.Id == humanPlayer.Id);

                int npcIndex =
                    (humanIndex + game.Players.Count - 1) %
                    game.Players.Count;

                var npc = game.Players[npcIndex];

                if (npc.Type != PlayerType.NPC || npc.IsEliminated)
                {
                    return BadRequest(
                        "Could not identify an eligible NPC.");
                }

                game.RoundNumber = 2;
                game.CurrentTurnIndex = npcIndex;

                npc.PendingReinforcements = 0;
                npc.LastReinforcementRound = 2;
                npc.HasAttackedThisTurn = false;

                var attackingCountry = game.Countries.SingleOrDefault(
                    country => country.OwnerPlayerId == npc.Id);

                var humanCountry = game.Countries.SingleOrDefault(
                    country => country.OwnerPlayerId == humanPlayer.Id);

                var defendingCountry = game.Countries.FirstOrDefault(
                    country =>
                        country.OwnerPlayerId != npc.Id &&
                        country.OwnerPlayerId != humanPlayer.Id);

                if (attackingCountry == null ||
                    defendingCountry == null ||
                    humanCountry == null)
                {
                    return BadRequest(
                        "Could not find the required test countries.");
                }

                var defendingPlayer = game.Players.SingleOrDefault(
                    player => player.Id == defendingCountry.OwnerPlayerId);

                if (defendingPlayer == null ||
                    defendingPlayer.Type != PlayerType.NPC ||
                    defendingPlayer.IsEliminated)
                {
                    return BadRequest(
                        "The selected defending country does not belong to an eligible NPC.");
                }

                attackingCountry.Soldiers = 8;
                defendingCountry.Soldiers = 20;
                humanCountry.Soldiers = 100;

                foreach (var country in game.Countries.Where(
                    country =>
                        country.CountryId != attackingCountry.CountryId &&
                        country.CountryId != defendingCountry.CountryId &&
                        country.CountryId != humanCountry.CountryId))
                {
                    country.Soldiers = 1;
                }

                _battleService.StartAttack(
                    game,
                    npc.Id,
                    attackingCountry.CountryId,
                    defendingCountry.CountryId);

                bool gameUpdated =
                    await _gameRepository.UpdateAsync(game);

                if (!gameUpdated)
                {
                    return StatusCode(
                        500,
                        "Could not save the prepared difficult battle.");
                }

                var result =
                    await _npcSimulationService.ProcessNextNpcTurnAsync(
                        game.Id,
                        HttpContext.RequestAborted);

                return await CreateStepResponseAsync(
                    result,
                    npc.DisplayName,
                    humanPlayer.DisplayName);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = ex.Message });
            }
        }

        // Creates a test in which an NPC owns two countries.
        // Diagnostic information is collected before and after
        // the NPC makes its decision.
        [HttpGet]
        public async Task<IActionResult> StartTransferTest()
        {
            if (!_environment.IsDevelopment())
            {
                return NotFound();
            }

            try
            {
                var countries =
                    await _countryRepository.GetActiveCountriesAsync();

                if (countries.Count < 10)
                {
                    return BadRequest(
                        "At least ten active countries are required.");
                }

                var game = await _gameService.CreateGameAsync(
                    "TEST_NPC_SOLDIER_TRANSFER",
                    "NPC Soldier Transfer Tester",
                    countries[0].Id);

                var humanPlayer = game.Players.Single(
                    player => player.Type == PlayerType.Human);

                int humanIndex = game.Players.FindIndex(
                    player => player.Id == humanPlayer.Id);

                // Place an eligible NPC immediately before the human.
                int npcIndex =
                    (humanIndex + game.Players.Count - 1) %
                    game.Players.Count;

                var npc = game.Players[npcIndex];

                if (npc.Type != PlayerType.NPC || npc.IsEliminated)
                {
                    return BadRequest(
                        "Could not identify an eligible NPC.");
                }

                // Find another NPC who will donate a country
                // to the test NPC.
                var donorPlayer = game.Players.FirstOrDefault(
                    player =>
                        player.Type == PlayerType.NPC &&
                        player.Id != npc.Id &&
                        !player.IsEliminated);

                if (donorPlayer == null)
                {
                    return BadRequest(
                        "Could not find another eligible NPC.");
                }

                var sourceCountry = game.Countries.SingleOrDefault(
                    country => country.OwnerPlayerId == npc.Id);

                var destinationCountry = game.Countries.SingleOrDefault(
                    country => country.OwnerPlayerId == donorPlayer.Id);

                var humanCountry = game.Countries.SingleOrDefault(
                    country => country.OwnerPlayerId == humanPlayer.Id);

                if (sourceCountry == null ||
                    destinationCountry == null ||
                    humanCountry == null)
                {
                    return BadRequest(
                        "Could not find the required test countries.");
                }

                // Prepare the game for Round 2.
                game.RoundNumber = 2;
                game.CurrentTurnIndex = npcIndex;

                // No reinforcements: this test focuses on transfers.
                npc.PendingReinforcements = 0;
                npc.LastReinforcementRound = 2;
                npc.HasAttackedThisTurn = false;

                // Give the test NPC ownership of the second country.
                destinationCountry.OwnerPlayerId = npc.Id;

                // The donor now owns no countries, so eliminate it.
                donorPlayer.IsEliminated = true;
                donorPlayer.PendingReinforcements = 0;

                // Create a strong source country and a weaker
                // destination country to give the NPC a reason
                // to consider transferring soldiers.
                sourceCountry.Soldiers = 30;
                destinationCountry.Soldiers = 3;

                // Keep the human country out of the transfer test.
                humanCountry.Soldiers = 100;

                // Keep all other opponents weak.
                foreach (var country in game.Countries.Where(
                    country =>
                        country.CountryId != sourceCountry.CountryId &&
                        country.CountryId != destinationCountry.CountryId &&
                        country.CountryId != humanCountry.CountryId))
                {
                    country.Soldiers = 1;
                }

                bool gameUpdated =
                    await _gameRepository.UpdateAsync(game);

                if (!gameUpdated)
                {
                    return StatusCode(
                        500,
                        "Could not save the prepared NPC transfer test game.");
                }

                // Re-fetch the game from MongoDB. This verifies
                // the actual saved state before the NPC acts.
                var persistedGame =
                    await _gameRepository.GetByIdAsync(game.Id);

                if (persistedGame == null)
                {
                    return StatusCode(
                        500,
                        "The prepared transfer test game could not be reloaded from MongoDB.");
                }

                // Capture every country owned by the test NPC
                // immediately before its decision.
                var preparedNpcCountries =
                    GetNpcCountrySummary(persistedGame, npc.Id);

                bool preparedStateVerified =
                    persistedGame.Countries.Any(
                        country =>
                            country.CountryId == sourceCountry.CountryId &&
                            country.OwnerPlayerId == npc.Id &&
                            country.Soldiers == 30) &&
                    persistedGame.Countries.Any(
                        country =>
                            country.CountryId == destinationCountry.CountryId &&
                            country.OwnerPlayerId == npc.Id &&
                            country.Soldiers == 3);

                var preparedStateDiagnostics = new
                {
                    preparedStateVerified,
                    expectedSourceCountry = sourceCountry.CountryName,
                    expectedSourceSoldiers = 30,
                    expectedDestinationCountry = destinationCountry.CountryName,
                    expectedDestinationSoldiers = 3,
                    npcCountryCountBeforeDecision =
                        preparedNpcCountries.Count,
                    npcCountriesBeforeDecision = preparedNpcCountries
                };

                // Process exactly one NPC simulation step.
                var result =
                    await _npcSimulationService.ProcessNextNpcTurnAsync(
                        game.Id,
                        HttpContext.RequestAborted);

                return await CreateStepResponseAsync(
                    result,
                    npc.DisplayName,
                    humanPlayer.DisplayName,
                    npc.Id,
                    preparedStateDiagnostics);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = ex.Message });
            }
        }

        // Processes one additional simulation step for an existing game.
        [HttpGet]
        public async Task<IActionResult> NextStep(string gameId)
        {
            if (!_environment.IsDevelopment())
            {
                return NotFound();
            }

            if (!ObjectId.TryParse(gameId, out var parsedGameId))
            {
                return BadRequest(
                    "Provide a valid gameId from the Start response.");
            }

            try
            {
                var result =
                    await _npcSimulationService.ProcessNextNpcTurnAsync(
                        parsedGameId,
                        HttpContext.RequestAborted);

                return await CreateStepResponseAsync(result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = ex.Message });
            }
        }

        // Creates a readable list of countries currently owned by an NPC.
        private static List<object> GetNpcCountrySummary(
            Game game,
            string npcPlayerId)
        {
            return game.Countries
                .Where(country => country.OwnerPlayerId == npcPlayerId)
                .OrderBy(country => country.CountryName)
                .Select(country => (object)new
                {
                    country.CountryId,
                    country.CountryName,
                    country.Soldiers,
                    country.InitialSoldiers,
                    country.OwnerPlayerId
                })
                .ToList();
        }

        // Returns a readable summary and checks event persistence.
        // Optional diagnostics are included for the transfer test.
        private async Task<IActionResult> CreateStepResponseAsync(
            NpcSimulationResult result,
            string? npcName = null,
            string? humanName = null,
            string? diagnosticNpcPlayerId = null,
            object? preparedStateDiagnostics = null)
        {
            var savedEvents =
                await _gameEventRepository.GetByGameIdAsync(result.Game.Id);

            var returnedEventIds = result.NewEvents
                .Select(gameEvent => gameEvent.Id)
                .ToHashSet();

            bool allReturnedEventsWereSaved =
                result.NewEvents.All(
                    gameEvent => savedEvents.Any(
                        savedEvent => savedEvent.Id == gameEvent.Id));

            string? currentPlayerName = null;

            if (result.Game.CurrentTurnIndex >= 0 &&
                result.Game.CurrentTurnIndex < result.Game.Players.Count)
            {
                currentPlayerName =
                    result.Game.Players[
                        result.Game.CurrentTurnIndex].DisplayName;
            }

            // Identify the NPC's decision events and actual transfer events.
            var npcDecisionEvents = result.NewEvents
                .Where(gameEvent =>
                    gameEvent.EventType == GameEventType.NpcDecisionMade)
                .Select(gameEvent => new
                {
                    gameEvent.SequenceNumber,
                    gameEvent.Description,
                    details = gameEvent.Details.ToJson()
                })
                .ToList();

            var actualTransferEvents = result.NewEvents
                .Where(gameEvent =>
                    gameEvent.EventType == GameEventType.SoldiersTransferred)
                .Select(gameEvent => new
                {
                    gameEvent.SequenceNumber,
                    gameEvent.Description,
                    details = gameEvent.Details.ToJson()
                })
                .ToList();

            // Include the current country ownership and soldier counts
            // only when this is the dedicated transfer test.
            object? transferDiagnostics = null;

            if (!string.IsNullOrWhiteSpace(diagnosticNpcPlayerId))
            {
                var currentNpcCountries =
                    GetNpcCountrySummary(
                        result.Game,
                        diagnosticNpcPlayerId);

                transferDiagnostics = new
                {
                    preparedState = preparedStateDiagnostics,

                    npcCountriesAfterDecision = currentNpcCountries,

                    npcCountryCountAfterDecision =
                        currentNpcCountries.Count,

                    npcDecisionEvents,

                    actualTransferEvents,

                    transferEventRecorded =
                        actualTransferEvents.Count > 0
                };
            }

            return Json(new
            {
                gameId = result.Game.Id.ToString(),
                npc = npcName,
                human = humanName,

                step = new
                {
                    result.StepType,
                    result.ProcessedNpcTurn,
                    result.ProcessedBattlePhase,
                    result.AttackStarted,
                    result.AttackStillInProgress,
                    result.IsHumanTurn,
                    result.IsGameCompleted,
                    currentPlayerName,
                    result.Message,

                    newEvents = result.NewEvents.Select(
                        gameEvent => new
                        {
                            id = gameEvent.Id.ToString(),
                            gameEvent.SequenceNumber,
                            eventType = gameEvent.EventType.ToString(),
                            gameEvent.Description,
                            details = gameEvent.Details.ToJson()
                        }).ToList()
                },

                transferDiagnostics,

                allReturnedEventsWereSaved,
                savedGameEventCount = savedEvents.Count,
                returnedEventCount = returnedEventIds.Count
            });
        }
    }
}
