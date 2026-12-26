using Dominara.Data;
using Dominara.Models;
// Import the country model and repository.
using Dominara.Repositories;
// Import the service responsible for calculating starting soldiers.
using Dominara.Services;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Diagnostics;

namespace Dominara.Controllers
{
    public class HomeController : Controller
    {

        // Stores the MongoDB context so this controller can access the database.
        private readonly MongoDbContext _mongoDbContext;
        // Stores the country repository.
        private readonly CountryRepository _countryRepository;
        // Stores the soldier calculation service.
        private readonly SoldierCalculationService _soldierCalculationService;
        // Provides access to the game creation logic.
        private readonly GameService _gameService;
        // Provides the functionality for managing player turns.
        private readonly TurnManager _turnManager;
        // Handles reinforcement calculations and soldier allocation.
        private readonly ReinforcementService _reinforcementService;
        // Provides the functionality for transferring soldiers between countries
        private readonly SoldierTransferService _soldierTransferService;
        // Provides the dice-based battle and attack operations.
        private readonly BattleService _battleService;
        // Provides country conquest and reward operations.
        private readonly ConquestService _conquestService;
        // Provides the functionality for determining when a game has ended
        private readonly GameEndService _gameEndService;
        // Handles communication with the Groq AI service.
        private readonly GroqAiService _groqAiService;
        // Generates strategic decisions for NPC participants.
        private readonly NpcStrategyService _npcStrategyService;
        // Executes strategic decisions made by NPC opponents.
        private readonly NpcTurnService _npcTurnService;
        // Generates AI commentary using actual battle results.
        private readonly BattleCommentaryService _battleCommentaryService;
        // Coordinates the automatic processing of NPC turns.
        private readonly NpcSimulationService _npcSimulationService;

        // Constructor: receives MongoDbContext and CountryRepository through dependency injection.
        public HomeController(MongoDbContext mongoDbContext, CountryRepository countryRepository, SoldierCalculationService soldierCalculationService, GameService gameService, 
            TurnManager turnManager, ReinforcementService reinforcementService ,SoldierTransferService soldierTransferService , BattleService battleService , ConquestService conquestService
            ,GameEndService gameEndService ,GroqAiService groqAiService, NpcStrategyService npcStrategyService, NpcTurnService npcTurnService, BattleCommentaryService battleCommentaryService ,
            NpcSimulationService npcSimulationService)
        {
            _mongoDbContext = mongoDbContext;
            _countryRepository = countryRepository;
            _soldierCalculationService = soldierCalculationService;
            _gameService = gameService;
            _turnManager = turnManager;
            _reinforcementService = reinforcementService;
            _soldierTransferService = soldierTransferService;
            _battleService = battleService;
            _conquestService = conquestService;
            _gameEndService = gameEndService;
            _groqAiService = groqAiService;
            _npcStrategyService = npcStrategyService;
            _npcTurnService = npcTurnService;
            _battleCommentaryService = battleCommentaryService;
            _npcSimulationService = npcSimulationService;
        }


        public IActionResult Index()
        {
            return View();
        }

        // Temporarily tests whether countries can be retrieved from MongoDB.
        public async Task<IActionResult> TestCountries()
        {
            // Retrieve all active countries from the country repository.
            var countries = await _countryRepository.GetActiveCountriesAsync();

            // Convert the retrieved country information into readable text.
            var result = countries.Select(country =>
                $"{country.Id} - {country.CountryName} - Population: {country.Population}");

            // Display the number of countries and their details in the browser.
            return Content(
                $"Total active countries retrieved: {countries.Count}\n\n" +
                string.Join("\n", result)
            );
        }

        // Temporarily tests the soldier calculation rules.
        public IActionResult TestSoldierCalculation()
        {
            // Define population examples to test different thresholds.
            var testPopulations = new long[]
            {
                2_600_000,      // 1 soldier
                5_000_000,      // 1 soldier: exact first boundary
                5_000_001,      // 2 soldiers: just above first boundary
                10_000_000,     // 2 soldiers
                10_000_001,     // 3 soldiers
                25_000_000,     // 3 soldiers
                50_000_000,     // 4 soldiers
                65_453_084,     // 5 soldiers: South Africa
                75_000_000,     // 5 soldiers
                100_000_000,    // 6 soldiers
                125_000_000,    // 7 soldiers
                150_000_000,    // 8 soldiers
                150_000_001     // 9 soldiers
            };

            // Calculate the starting soldiers for each population.
            var results = testPopulations.Select(population =>
            {
                int soldiers = _soldierCalculationService
                    .CalculateStartingSoldiers(population);

                return $"Population: {population:N0} | Soldiers: {soldiers}";
            });

            // Display the test results in the browser.
            return Content(string.Join("\n", results));
        }

        // Tests whether invalid negative population values are rejected.
        public IActionResult TestInvalidPopulation()
        {
            try
            {
                // Attempt to calculate soldiers using an invalid population.
                _soldierCalculationService.CalculateStartingSoldiers(-100);

                return Content("ERROR: Negative population was accepted.");
            }
            catch (ArgumentOutOfRangeException)
            {
                // This is the expected result.
                return Content("SUCCESS: Negative population was correctly rejected.");
            }
        }


        // Temporarily tests the creation of a complete game session.
        public async Task<IActionResult> TestCreateGame()
        {
            // Retrieve available countries from MongoDB.
            var countries = await _countryRepository.GetActiveCountriesAsync();

            if (countries.Count == 0)
            {
                return Content("Test failed: No active countries found.");
            }

            // Use an available country for the test human player.
            var selectedCountry = countries[0];

            // Create a test game using a temporary user ID.
            var game = await _gameService.CreateGameAsync(
                "TEST_USER_001",
                "Test Player",
                selectedCountry.Id);

            // Count the different participant types.
            int humanCount = game.Players.Count(
                player => player.Type == PlayerType.Human);

            int npcCount = game.Players.Count(
                player => player.Type == PlayerType.NPC);

            // Check that every country has a unique ID.
            int uniqueCountryCount = game.Countries
                .Select(country => country.CountryId)
                .Distinct()
                .Count();

            // Check that each participant owns exactly one country.
            bool ownershipIsCorrect = game.Players.All(
                player => game.Countries.Count(
                    country => country.OwnerPlayerId == player.Id) == 1);

            // Display the test results in the browser.
            return Content(
                $"GAME CREATION TEST\n\n" +
                $"Game ID: {game.Id}\n" +
                $"Status: {game.Status}\n" +
                $"Players: {game.Players.Count}\n" +
                $"Human players: {humanCount}\n" +
                $"NPCs: {npcCount}\n" +
                $"Countries: {game.Countries.Count}\n" +
                $"Unique countries: {uniqueCountryCount}\n" +
                $"Ownership correct: {ownershipIsCorrect}\n" +
                $"First player: {game.Players[game.CurrentTurnIndex].DisplayName}"
            );
        }


        // Temporarily tests turn progression without changing MongoDB data.
        public IActionResult TestTurnManager()
        {
            // Create a small test game with three participants.
            var testGame = new Game
            {
                RoundNumber = 1,
                CurrentTurnIndex = 0,

                Players = new List<GamePlayer>
        {
            new GamePlayer
            {
                Id = "PLAYER_1",
                DisplayName = "Human Player",
                Type = PlayerType.Human,
                IsEliminated = false,
                TurnOrder = 1
            },

            new GamePlayer
            {
                Id = "NPC_1",
                DisplayName = "Eliminated NPC",
                Type = PlayerType.NPC,
                IsEliminated = true,
                TurnOrder = 2
            },

            new GamePlayer
            {
                Id = "NPC_2",
                DisplayName = "Active NPC",
                Type = PlayerType.NPC,
                IsEliminated = false,
                TurnOrder = 3
            }
        }
            };

            // Record the initial participant.
            var firstPlayer = _turnManager.GetCurrentPlayer(testGame);

            // Move to the next eligible participant.
            var secondPlayer = _turnManager.MoveToNextPlayer(testGame);

            // Move again. This should start a new round.
            var thirdPlayer = _turnManager.MoveToNextPlayer(testGame);

            // Move once more to verify that the eliminated NPC is still skipped.
            var fourthPlayer = _turnManager.MoveToNextPlayer(testGame);

            // Display the results in the browser.
            return Content(
                $"Initial player: {firstPlayer.DisplayName}\n" +
                $"Next player: {secondPlayer?.DisplayName}\n" +
                $"Round after second turn: {testGame.RoundNumber - 1}\n" +
                $"Next player: {thirdPlayer?.DisplayName}\n" +
                $"Current round: {testGame.RoundNumber}\n" +
                $"Next player: {fourthPlayer?.DisplayName}\n" +
                $"Final round: {testGame.RoundNumber}\n" +
                $"Final turn index: {testGame.CurrentTurnIndex}"
            );
        }

        // Temporarily tests advancing a turn in a saved MongoDB game.
        public async Task<IActionResult> TestAdvanceTurn()
        {
            // Replace these placeholders with the values copied from Compass.
            var gameId = ObjectId.Parse("6ae7e2506a202bd1be0a7cb5");
            string currentPlayerId = "f6dabcb995644f7d989a95a6090de9b1";

            // Advance the game to the next eligible participant.
            var updatedGame = await _gameService.AdvanceTurnAsync(
                gameId,
                currentPlayerId);

            // Identify the participant who now has the turn.
            var nextPlayer = updatedGame.Players[
                updatedGame.CurrentTurnIndex];

            // Display the updated game information.
            return Content(
                $"Turn advanced successfully!\n" +
                $"Next participant: {nextPlayer.DisplayName}\n" +
                $"Current round: {updatedGame.RoundNumber}\n" +
                $"Current turn index: {updatedGame.CurrentTurnIndex}"
            );
        }


        public IActionResult TestReinforcementService()
        {
            // Create a test game with one human player and one NPC.
            var testGame = new Game
            {
                RoundNumber = 2,

                Players = new List<GamePlayer>
        {
            new GamePlayer
            {
                Id = "PLAYER_1",
                DisplayName = "Human Player",
                Type = PlayerType.Human,
                IsEliminated = false
            },
            new GamePlayer
            {
                Id = "NPC_1",
                DisplayName = "NPC 1",
                Type = PlayerType.NPC,
                IsEliminated = false
            }
        },

                // Three countries belong to the human player.
                // One country belongs to the NPC.
                Countries = new List<GameCountry>
        {
            new GameCountry
            {
                CountryId = "SA",
                CountryName = "South Africa",
                Soldiers = 5,
                OwnerPlayerId = "PLAYER_1"
            },
            new GameCountry
            {
                CountryId = "IND",
                CountryName = "India",
                Soldiers = 9,
                OwnerPlayerId = "PLAYER_1"
            },
            new GameCountry
            {
                CountryId = "BRA",
                CountryName = "Brazil",
                Soldiers = 4,
                OwnerPlayerId = "PLAYER_1"
            },
            new GameCountry
            {
                CountryId = "USA",
                CountryName = "United States",
                Soldiers = 6,
                OwnerPlayerId = "NPC_1"
            }
        }
            };

            // Check that three owned countries provide six soldiers.
            int availableSoldiers =
                _reinforcementService.CalculateReinforcements(
                    testGame, "PLAYER_1");

            // Verify that Round 1 does not provide reinforcements.
            testGame.RoundNumber = 1;

            int roundOneSoldiers =
                _reinforcementService.CalculateReinforcements(
                    testGame, "PLAYER_1");

            // Return to Round 2 for the allocation test.
            testGame.RoundNumber = 2;

            // Distribute all six soldiers among the three owned countries.
            var allocations = new Dictionary<string, int>
            {
                { "SA", 2 },
                { "IND", 3 },
                { "BRA", 1 }
            };

            _reinforcementService.AllocateReinforcements( testGame, "PLAYER_1", allocations);

            // Display the results for verification.
            return Content(
                $"Available reinforcements: {availableSoldiers}\n" +
                $"Round 1 reinforcements: {roundOneSoldiers}\n\n" +
                $"South Africa: {testGame.Countries[0].Soldiers} soldiers\n" +
                $"India: {testGame.Countries[1].Soldiers} soldiers\n" +
                $"Brazil: {testGame.Countries[2].Soldiers} soldiers\n" +
                $"United States: {testGame.Countries[3].Soldiers} soldiers"
            );
        }

        public IActionResult TestInvalidReinforcements()
        {
            // Creates a fresh test game for each validation scenario.
            Game CreateTestGame(bool eliminatePlayer = false)
            {
                return new Game
                {
                    RoundNumber = 2,

                    Players = new List<GamePlayer>
            {
                new GamePlayer
                {
                    Id = "PLAYER_1",
                    DisplayName = "Human Player",
                    Type = PlayerType.Human,
                    IsEliminated = eliminatePlayer
                },
                new GamePlayer
                {
                    Id = "NPC_1",
                    DisplayName = "NPC 1",
                    Type = PlayerType.NPC,
                    IsEliminated = false
                }
            },

                    Countries = new List<GameCountry>
            {
                new GameCountry
                {
                    CountryId = "SA",
                    CountryName = "South Africa",
                    Soldiers = 5,
                    OwnerPlayerId = "PLAYER_1"
                },
                new GameCountry
                {
                    CountryId = "IND",
                    CountryName = "India",
                    Soldiers = 9,
                    OwnerPlayerId = "PLAYER_1"
                },
                new GameCountry
                {
                    CountryId = "BRA",
                    CountryName = "Brazil",
                    Soldiers = 4,
                    OwnerPlayerId = "PLAYER_1"
                },
                new GameCountry
                {
                    CountryId = "USA",
                    CountryName = "United States",
                    Soldiers = 6,
                    OwnerPlayerId = "NPC_1"
                }
            }
                };
            }

            var results = new List<string>();

            // Test 1: Attempt to allocate soldiers to an NPC's country.
            try
            {
                var game = CreateTestGame();

                var allocation = new Dictionary<string, int>
                {
                    { "SA", 2 },
                    { "IND", 2 },
                    { "BRA", 1 },
                    { "USA", 1 }
                };

                _reinforcementService.AllocateReinforcements(
                    game, "PLAYER_1", allocation);

                results.Add("Enemy country test: FAILED - allocation was accepted.");
            }
            catch (InvalidOperationException)
            {
                results.Add("Enemy country test: PASSED - allocation rejected.");
            }

            // Test 2: Attempt to allocate fewer than the six available soldiers.
            try
            {
                var game = CreateTestGame();

                var allocation = new Dictionary<string, int>
                {
                    { "SA", 2 },
                    { "IND", 2 },
                    { "BRA", 0 }
                };

                _reinforcementService.AllocateReinforcements(game, "PLAYER_1", allocation);

                results.Add("Incorrect total test: FAILED - allocation was accepted.");
            }
            catch (InvalidOperationException)
            {
                results.Add("Incorrect total test: PASSED - allocation rejected.");
            }

            // Test 3: Attempt to allocate soldiers as an eliminated player.
            try
            {
                var game = CreateTestGame(eliminatePlayer: true);

                var allocation = new Dictionary<string, int>
                {
                    { "SA", 2 },
                    { "IND", 3 },
                    { "BRA", 1 }
                };

                _reinforcementService.AllocateReinforcements( game, "PLAYER_1", allocation);

                results.Add("Eliminated player test: FAILED - allocation was accepted.");
            }
            catch (InvalidOperationException)
            {
                results.Add("Eliminated player test: PASSED - allocation rejected.");
            }

            return Content(string.Join("\n", results));
        }

        public IActionResult TestSoldierTransfers()
        {
            // Creates a fresh test game for each scenario.
            Game CreateTestGame(bool attackInProgress = false)
            {
                return new Game
                {
                    CurrentTurnIndex = 0,
                    IsAttackInProgress = attackInProgress,

                    Players = new List<GamePlayer>
            {
                new GamePlayer
                {
                    Id = "PLAYER_1",
                    DisplayName = "Human Player",
                    Type = PlayerType.Human
                },
                new GamePlayer
                {
                    Id = "NPC_1",
                    DisplayName = "NPC 1",
                    Type = PlayerType.NPC
                }
            },

                    Countries = new List<GameCountry>
            {
                new GameCountry
                {
                    CountryId = "SA",
                    CountryName = "South Africa",
                    Soldiers = 10,
                    OwnerPlayerId = "PLAYER_1"
                },
                new GameCountry
                {
                    CountryId = "IND",
                    CountryName = "India",
                    Soldiers = 5,
                    OwnerPlayerId = "PLAYER_1"
                },
                new GameCountry
                {
                    CountryId = "USA",
                    CountryName = "United States",
                    Soldiers = 8,
                    OwnerPlayerId = "NPC_1"
                }
            }
                };
            }

            var results = new List<string>();

            // Test 1: A valid transfer between two countries owned by the player.
            try
            {
                var game = CreateTestGame();

                _soldierTransferService.TransferSoldiers(
                    game, "PLAYER_1", "SA", "IND", 4);

                bool correctResult =
                    game.Countries.First(c => c.CountryId == "SA").Soldiers == 6 &&
                    game.Countries.First(c => c.CountryId == "IND").Soldiers == 9;

                results.Add(correctResult
                    ? "Valid transfer test: PASSED."
                    : "Valid transfer test: FAILED - incorrect soldier counts.");
            }
            catch (Exception ex)
            {
                results.Add($"Valid transfer test: FAILED - {ex.Message}");
            }

            // Test 2: A player cannot transfer soldiers to an NPC's country.
            try
            {
                var game = CreateTestGame();

                _soldierTransferService.TransferSoldiers(
                    game, "PLAYER_1", "SA", "USA", 2);

                results.Add("Enemy country test: FAILED - transfer was accepted.");
            }
            catch (InvalidOperationException)
            {
                results.Add("Enemy country test: PASSED - transfer rejected.");
            }

            // Test 3: The source country must retain at least one soldier.
            try
            {
                var game = CreateTestGame();

                _soldierTransferService.TransferSoldiers(
                    game, "PLAYER_1", "SA", "IND", 10);

                results.Add("Minimum soldier test: FAILED - transfer was accepted.");
            }
            catch (InvalidOperationException)
            {
                results.Add("Minimum soldier test: PASSED - transfer rejected.");
            }

            // Test 4: Transfers are prohibited during an attack.
            try
            {
                var game = CreateTestGame(attackInProgress: true);

                _soldierTransferService.TransferSoldiers(
                    game, "PLAYER_1", "SA", "IND", 2);

                results.Add("Attack in progress test: FAILED - transfer was accepted.");
            }
            catch (InvalidOperationException)
            {
                results.Add("Attack in progress test: PASSED - transfer rejected.");
            }

            // Test 5: A participant cannot transfer soldiers during another player's turn.
            try
            {
                var game = CreateTestGame();

                _soldierTransferService.TransferSoldiers(
                    game, "NPC_1", "USA", "SA", 2);

                results.Add("Wrong turn test: FAILED - transfer was accepted.");
            }
            catch (InvalidOperationException)
            {
                results.Add("Wrong turn test: PASSED - transfer rejected.");
            }

            return Content(string.Join("\n", results));
        }


        public IActionResult TestBattleService()
        {
            // Creates a fresh game with two participants and three countries.
            Game CreateTestGame()
            {
                return new Game
                {
                    CurrentTurnIndex = 0,
                    RoundNumber = 1,

                    Players = new List<GamePlayer>
            {
                new GamePlayer
                {
                    Id = "PLAYER_1",
                    DisplayName = "Human Player",
                    Type = PlayerType.Human
                },
                new GamePlayer
                {
                    Id = "NPC_1",
                    DisplayName = "NPC 1",
                    Type = PlayerType.NPC
                }
            },

                    Countries = new List<GameCountry>
            {
                new GameCountry
                {
                    CountryId = "SA",
                    CountryName = "South Africa",
                    Soldiers = 8,
                    OwnerPlayerId = "PLAYER_1"
                },
                new GameCountry
                {
                    CountryId = "IND",
                    CountryName = "India",
                    Soldiers = 5,
                    OwnerPlayerId = "NPC_1"
                },
                new GameCountry
                {
                    CountryId = "BRA",
                    CountryName = "Brazil",
                    Soldiers = 4,
                    OwnerPlayerId = "PLAYER_1"
                }
            }
                };
            }

            var results = new List<string>();

            // Test 1: A participant can start a valid attack.
            try
            {
                var game = CreateTestGame();

                _battleService.StartAttack(
                    game, "PLAYER_1", "SA", "IND");

                bool correctResult =
                    game.IsAttackInProgress &&
                    game.ActiveAttackerPlayerId == "PLAYER_1" &&
                    game.ActiveAttackingCountryId == "SA" &&
                    game.ActiveDefendingCountryId == "IND" &&
                    game.Players[0].HasAttackedThisTurn;

                results.Add(correctResult
                    ? "Valid attack test: PASSED."
                    : "Valid attack test: FAILED - attack state is incorrect.");
            }
            catch (Exception ex)
            {
                results.Add($"Valid attack test: FAILED - {ex.Message}");
            }

            // Test 2: A country with fewer than two soldiers cannot attack.
            try
            {
                var game = CreateTestGame();
                game.Countries[0].Soldiers = 1;

                _battleService.StartAttack(
                    game, "PLAYER_1", "SA", "IND");

                results.Add("Minimum attack soldiers test: FAILED - attack was accepted.");
            }
            catch (InvalidOperationException)
            {
                results.Add("Minimum attack soldiers test: PASSED - attack rejected.");
            }

            // Test 3: A participant cannot start a second attack in the same turn.
            try
            {
                var game = CreateTestGame();

                _battleService.StartAttack(
                    game, "PLAYER_1", "SA", "IND");

                // Stop the first attack, then attempt to start another one.
                _battleService.StopAttack(game, "PLAYER_1");

                _battleService.StartAttack(
                    game, "PLAYER_1", "BRA", "IND");

                results.Add("One attack per turn test: FAILED - second attack was accepted.");
            }
            catch (InvalidOperationException)
            {
                results.Add("One attack per turn test: PASSED - second attack rejected.");
            }

            // Test 4: One battle phase rolls the correct number of dice and applies losses.
            try
            {
                var game = CreateTestGame();

                _battleService.StartAttack(
                    game, "PLAYER_1", "SA", "IND");

                int originalAttackerSoldiers = 8;
                int originalDefenderSoldiers = 5;

                var battleResult = _battleService.ResolveBattlePhase(game);

                bool correctResult =
                    battleResult.AttackerDice.Count == 5 &&
                    battleResult.DefenderDice.Count == 5 &&
                    battleResult.AttackerLosses + battleResult.DefenderLosses <= 5 &&
                    game.Countries[0].Soldiers ==
                        originalAttackerSoldiers - battleResult.AttackerLosses &&
                    game.Countries[1].Soldiers ==
                        originalDefenderSoldiers - battleResult.DefenderLosses &&
                    game.Countries[0].Soldiers >= 1;

                results.Add(correctResult
                    ? "Battle resolution test: PASSED."
                    : "Battle resolution test: FAILED - dice or soldier counts are incorrect.");
            }
            catch (Exception ex)
            {
                results.Add($"Battle resolution test: FAILED - {ex.Message}");
            }

            // Test 5: The attacker can voluntarily stop an active attack.
            try
            {
                var game = CreateTestGame();

                _battleService.StartAttack(
                    game, "PLAYER_1", "SA", "IND");

                _battleService.StopAttack(game, "PLAYER_1");

                bool correctResult =
                    !game.IsAttackInProgress &&
                    game.ActiveAttackerPlayerId == null &&
                    game.ActiveAttackingCountryId == null &&
                    game.ActiveDefendingCountryId == null;

                results.Add(correctResult
                    ? "Stop attack test: PASSED."
                    : "Stop attack test: FAILED - attack was not cleared.");
            }
            catch (Exception ex)
            {
                results.Add($"Stop attack test: FAILED - {ex.Message}");
            }

            // Test 6: A participant cannot attack while another attack is active.
            try
            {
                var game = CreateTestGame();

                _battleService.StartAttack(
                    game, "PLAYER_1", "SA", "IND");

                _battleService.StartAttack(
                    game, "PLAYER_1", "BRA", "IND");

                results.Add("Active attack protection test: FAILED - second attack was accepted.");
            }
            catch (InvalidOperationException)
            {
                results.Add("Active attack protection test: PASSED - second attack rejected.");
            }

            return Content(string.Join("\n", results));
        }


        public IActionResult TestConquestService()
        {
            // Creates a fresh game with an active attack awaiting conquest.
            Game CreateTestGame()
            {
                return new Game
                {
                    Status = GameStatus.InProgress,
                    CurrentTurnIndex = 0,
                    RoundNumber = 1,

                    IsAttackInProgress = true,
                    ActiveAttackerPlayerId = "PLAYER_1",
                    ActiveAttackingCountryId = "SA",
                    ActiveDefendingCountryId = "IND",

                    Players = new List<GamePlayer>
            {
                new GamePlayer
                {
                    Id = "PLAYER_1",
                    DisplayName = "Human Player",
                    Type = PlayerType.Human
                },
                new GamePlayer
                {
                    Id = "NPC_1",
                    DisplayName = "NPC 1",
                    Type = PlayerType.NPC
                }
            },

                    Countries = new List<GameCountry>
            {
                new GameCountry
                {
                    CountryId = "SA",
                    CountryName = "South Africa",
                    InitialSoldiers = 8,
                    Soldiers = 8,
                    OwnerPlayerId = "PLAYER_1"
                },
                new GameCountry
                {
                    CountryId = "IND",
                    CountryName = "India",
                    InitialSoldiers = 9,
                    Soldiers = 0,
                    OwnerPlayerId = "NPC_1"
                },
                new GameCountry
                {
                    CountryId = "VAT",
                    CountryName = "Vatican City",
                    InitialSoldiers = 1,
                    Soldiers = 1,
                    OwnerPlayerId = "NPC_1"
                }
            }
                };
            }

            var results = new List<string>();

            // Test 1: Verify that conquest rewards follow the assignment formula.
            try
            {
                int indiaReward = _conquestService.CalculateConquestReward(9);
                int vaticanReward = _conquestService.CalculateConquestReward(1);
                int largerCountryReward = _conquestService.CalculateConquestReward(15);

                bool correctResults =
                    indiaReward == 4 &&
                    vaticanReward == 2 &&
                    largerCountryReward == 7;

                results.Add(correctResults
                    ? "Conquest reward calculation test: PASSED."
                    : "Conquest reward calculation test: FAILED.");
            }
            catch (Exception ex)
            {
                results.Add($"Conquest reward calculation test: FAILED - {ex.Message}");
            }

            // Test 2: Verify ownership transfer, reward and additional soldier transfer.
            try
            {
                var game = CreateTestGame();

                int reward = _conquestService.ConquerCountry(
                    game, "PLAYER_1", "SA", "IND", 3);

                var attackingCountry = game.Countries.First(
                    country => country.CountryId == "SA");

                var defendingCountry = game.Countries.First(
                    country => country.CountryId == "IND");

                bool correctResult =
                    reward == 4 &&
                    attackingCountry.Soldiers == 5 &&
                    defendingCountry.Soldiers == 7 &&
                    defendingCountry.OwnerPlayerId == "PLAYER_1" &&
                    !game.IsAttackInProgress &&
                    game.ActiveAttackingCountryId == null &&
                    game.ActiveDefendingCountryId == null;

                results.Add(correctResult
                    ? "Successful conquest test: PASSED."
                    : "Successful conquest test: FAILED - incorrect conquest result.");
            }
            catch (Exception ex)
            {
                results.Add($"Successful conquest test: FAILED - {ex.Message}");
            }

            // Test 3: A country with remaining soldiers cannot be conquered.
            try
            {
                var game = CreateTestGame();

                game.Countries.First(
                    country => country.CountryId == "IND").Soldiers = 2;

                _conquestService.ConquerCountry(
                    game, "PLAYER_1", "SA", "IND", 0);

                results.Add("Defender soldiers test: FAILED - conquest was accepted.");
            }
            catch (InvalidOperationException)
            {
                results.Add("Defender soldiers test: PASSED - conquest rejected.");
            }

            // Test 4: The attacking country must retain at least one soldier.
            try
            {
                var game = CreateTestGame();

                _conquestService.ConquerCountry(
                    game, "PLAYER_1", "SA", "IND", 8);

                results.Add("Minimum attacker soldiers test: FAILED - conquest was accepted.");
            }
            catch (InvalidOperationException)
            {
                results.Add("Minimum attacker soldiers test: PASSED - conquest rejected.");
            }

            // Test 5: Conquest details must match the active attack.
            try
            {
                var game = CreateTestGame();

                _conquestService.ConquerCountry(
                    game, "PLAYER_1", "SA", "VAT", 0);

                results.Add("Active attack validation test: FAILED - incorrect conquest was accepted.");
            }
            catch (InvalidOperationException)
            {
                results.Add("Active attack validation test: PASSED - incorrect conquest rejected.");
            }

            // Test 6: A completed game cannot process another conquest.
            try
            {
                var game = CreateTestGame();
                game.Status = GameStatus.Completed;

                _conquestService.ConquerCountry(
                    game, "PLAYER_1", "SA", "IND", 0);

                results.Add("Completed game test: FAILED - conquest was accepted.");
            }
            catch (InvalidOperationException)
            {
                results.Add("Completed game test: PASSED - conquest rejected.");
            }

            return Content(string.Join("\n", results));
        }


        public IActionResult TestGameEndService()
        {
            // Creates a test game with two participants and ten countries.
            Game CreateTestGame()
            {
                var game = new Game
                {
                    Status = GameStatus.InProgress,
                    RoundNumber = 2,
                    CurrentTurnIndex = 0,

                    Players = new List<GamePlayer>
            {
                new GamePlayer
                {
                    Id = "PLAYER_1",
                    DisplayName = "Human Player",
                    Type = PlayerType.Human
                },
                new GamePlayer
                {
                    Id = "NPC_1",
                    DisplayName = "NPC 1",
                    Type = PlayerType.NPC
                }
            }
                };

                // Give the first participant one country and the NPC nine countries.
                game.Countries.Add(new GameCountry
                {
                    CountryId = "COUNTRY_1",
                    CountryName = "Country 1",
                    OwnerPlayerId = "PLAYER_1",
                    Soldiers = 5,
                    InitialSoldiers = 5
                });

                for (int i = 2; i <= 10; i++)
                {
                    game.Countries.Add(new GameCountry
                    {
                        CountryId = $"COUNTRY_{i}",
                        CountryName = $"Country {i}",
                        OwnerPlayerId = "NPC_1",
                        Soldiers = 5,
                        InitialSoldiers = 5
                    });
                }

                return game;
            }

            var results = new List<string>();

            // Test 1: A participant with no countries should be eliminated.
            try
            {
                var game = CreateTestGame();

                // Transfer the NPC's final countries to the human player.
                foreach (var country in game.Countries)
                {
                    country.OwnerPlayerId = "PLAYER_1";
                }

                var result = _gameEndService.EvaluateGameEnd(game);

                bool passed =
                    game.Players.First(p => p.Id == "NPC_1").IsEliminated &&
                    result.EliminatedPlayerIds.Contains("NPC_1");

                results.Add(passed
                    ? "Player elimination test: PASSED."
                    : "Player elimination test: FAILED.");
            }
            catch (Exception ex)
            {
                results.Add($"Player elimination test: FAILED - {ex.Message}");
            }

            // Test 2: A participant who still owns a country must not be eliminated.
            try
            {
                var game = CreateTestGame();

                var result = _gameEndService.EvaluateGameEnd(game);

                bool passed =
                    !game.Players.First(p => p.Id == "PLAYER_1").IsEliminated &&
                    !game.Players.First(p => p.Id == "NPC_1").IsEliminated &&
                    !result.IsGameCompleted;

                results.Add(passed
                    ? "Active participant test: PASSED."
                    : "Active participant test: FAILED.");
            }
            catch (Exception ex)
            {
                results.Add($"Active participant test: FAILED - {ex.Message}");
            }

            // Test 3: A participant who owns all ten countries should win.
            try
            {
                var game = CreateTestGame();

                foreach (var country in game.Countries)
                {
                    country.OwnerPlayerId = "PLAYER_1";
                }

                var result = _gameEndService.EvaluateGameEnd(game);

                bool passed =
                    result.IsGameCompleted &&
                    result.WinnerPlayerId == "PLAYER_1" &&
                    game.WinnerPlayerId == "PLAYER_1" &&
                    game.Status == GameStatus.Completed;

                results.Add(passed
                    ? "Victory condition test: PASSED."
                    : "Victory condition test: FAILED.");
            }
            catch (Exception ex)
            {
                results.Add($"Victory condition test: FAILED - {ex.Message}");
            }

            // Test 4: The game should continue if no participant owns all countries.
            try
            {
                var game = CreateTestGame();

                var result = _gameEndService.EvaluateGameEnd(game);

                bool passed =
                    !result.IsGameCompleted &&
                    result.WinnerPlayerId == null &&
                    game.Status == GameStatus.InProgress;

                results.Add(passed
                    ? "Game continues test: PASSED." : "Game continues test: FAILED.");
            }
            catch (Exception ex)
            {
                results.Add($"Game continues test: FAILED - {ex.Message}");
            }

            return Content(string.Join("\n", results));
        }

        // Tests the complete conquest process using a saved MongoDB game.
        public async Task<IActionResult> TestCompleteConquestAsync()
        {
            try
            {
                // Retrieve available countries to create a fresh test game.
                var countries = await _countryRepository.GetActiveCountriesAsync();

                if (countries.Count < 10)
                {
                    return Content("Test failed: At least ten active countries are required.");
                }

                // Create a new game specifically for this integration test.
                var game = await _gameService.CreateGameAsync(
                    "TEST_CONQUEST_INTEGRATION",
                    "Conquest Integration Tester",
                    countries[0].Id);

                // Identify the human participant and the country they initially own.
                var humanPlayer = game.Players.Single(
                    player => player.Type == PlayerType.Human);

                var attackingCountry = game.Countries.First(
                    country => country.OwnerPlayerId == humanPlayer.Id);

                // Select an NPC-owned country as the conquest target.
                var defendingCountry = game.Countries.First(
                    country => country.OwnerPlayerId != humanPlayer.Id);

                var previousOwner = game.Players.Single(
                    player => player.Id == defendingCountry.OwnerPlayerId);

                // Set up a simulated battle that the human player has won.
                // This avoids relying on random dice results during this integration test.
                game.CurrentTurnIndex = game.Players.FindIndex(
                    player => player.Id == humanPlayer.Id);

                attackingCountry.Soldiers = 10;
                defendingCountry.Soldiers = 0;

                game.IsAttackInProgress = true;
                game.ActiveAttackerPlayerId = humanPlayer.Id;
                game.ActiveAttackingCountryId = attackingCountry.CountryId;
                game.ActiveDefendingCountryId = defendingCountry.CountryId;

                humanPlayer.HasAttackedThisTurn = true;

                // Save the simulated battle state before completing the conquest.
                var gamesCollection =
                    _mongoDbContext.Database.GetCollection<Game>("Games");

                var filter = Builders<Game>.Filter.Eq(
                    existingGame => existingGame.Id, game.Id);

                var saveResult = await gamesCollection.ReplaceOneAsync(
                    filter, game);

                if (saveResult.MatchedCount == 0)
                {
                    return Content("Test failed: Could not save the simulated battle state.");
                }

                // Complete the conquest and trigger elimination and victory checks.
                int additionalSoldiers = 2;

                var updatedGame = await _gameService.CompleteConquestAsync(
                    game.Id,
                    humanPlayer.Id,
                    attackingCountry.CountryId,
                    defendingCountry.CountryId,
                    additionalSoldiers);

                // Retrieve the saved game events to verify event recording.
                var eventsCollection =
                    _mongoDbContext.Database.GetCollection<GameEvent>("GameEvents");

                var events = await eventsCollection
                    .Find(gameEvent => gameEvent.GameId == game.Id)
                    .SortBy(gameEvent => gameEvent.SequenceNumber)
                    .ToListAsync();

                // Retrieve the updated countries and participant information.
                var updatedAttackingCountry = updatedGame.Countries.First(
                    country => country.CountryId == attackingCountry.CountryId);

                var updatedDefendingCountry = updatedGame.Countries.First(
                    country => country.CountryId == defendingCountry.CountryId);

                var updatedPreviousOwner = updatedGame.Players.First(
                    player => player.Id == previousOwner.Id);

                // Verify that all expected changes were applied.
                bool conquestPassed =
                    updatedDefendingCountry.OwnerPlayerId == humanPlayer.Id &&
                    updatedDefendingCountry.Soldiers >= 2;

                bool transferPassed =
                    updatedAttackingCountry.Soldiers == 8;

                bool eliminationPassed =
                    updatedPreviousOwner.IsEliminated;

                bool conquestEventPassed = events.Any(
                    gameEvent => gameEvent.EventType == GameEventType.CountryConquered);

                bool eliminationEventPassed = events.Any(
                    gameEvent => gameEvent.EventType == GameEventType.PlayerEliminated);

                bool gameStillActive =
                    updatedGame.Status == GameStatus.InProgress;

                return Content(
                    $"CONQUEST INTEGRATION TEST\n\n" +
                    $"Game ID: {updatedGame.Id}\n" +
                    $"Conquest ownership test: {(conquestPassed ? "PASSED" : "FAILED")}\n" +
                    $"Soldier transfer test: {(transferPassed ? "PASSED" : "FAILED")}\n" +
                    $"Previous owner elimination test: {(eliminationPassed ? "PASSED" : "FAILED")}\n" +
                    $"Conquest event recording: {(conquestEventPassed ? "PASSED" : "FAILED")}\n" +
                    $"Elimination event recording: {(eliminationEventPassed ? "PASSED" : "FAILED")}\n" +
                    $"Game remains active: {(gameStillActive ? "PASSED" : "FAILED")}\n\n" +
                    $"Previous owner: {previousOwner.DisplayName}\n" +
                    $"Conquered country: {updatedDefendingCountry.CountryName}\n" +
                    $"Conquered country soldiers: {updatedDefendingCountry.Soldiers}\n" +
                    $"Attacking country soldiers: {updatedAttackingCountry.Soldiers}\n" +
                    $"Game status: {updatedGame.Status}"
                );
            }
            catch (Exception ex)
            {
                return Content(
                    $"CONQUEST INTEGRATION TEST FAILED\n\n{ex.Message}");
            }
        }

        // Tests reinforcement awards and allocations using a saved MongoDB game.
        public async Task<IActionResult> TestReinforcementIntegration()
        {
            try
            {
                // Retrieve available countries to create a fresh test game.
                var countries = await _countryRepository.GetActiveCountriesAsync();

                if (countries.Count < 10)
                {
                    return Content(
                        "Test failed: At least ten active countries are required.");
                }

                // Create a new game for this integration test.
                var game = await _gameService.CreateGameAsync(
                    "TEST_REINFORCEMENT_INTEGRATION",
                    "Reinforcement Integration Tester",
                    countries[0].Id);

                // Select the participant who will receive reinforcements.
                var nextPlayer = game.Players[0];

                // Select the participant whose turn will end.
                var currentPlayer = game.Players[^1];

                // Give the next participant two additional countries.
                // They will therefore control three countries in total.
                var donorCountries = game.Countries
                    .Where(country =>
                        country.OwnerPlayerId != nextPlayer.Id &&
                        country.OwnerPlayerId != currentPlayer.Id)
                    .Take(2)
                    .ToList();

                if (donorCountries.Count != 2)
                {
                    return Content(
                        "Test failed: Could not find two countries for the test setup.");
                }

                foreach (var country in donorCountries)
                {
                    country.OwnerPlayerId = nextPlayer.Id;
                }

                // Mark participants with no remaining countries as eliminated.
                foreach (var participant in game.Players)
                {
                    bool ownsCountry = game.Countries.Any(
                        country => country.OwnerPlayerId == participant.Id);

                    if (!ownsCountry)
                    {
                        participant.IsEliminated = true;
                    }
                }

                // Simulate the final participant in Round 1 taking their turn.
                // The next turn will wrap around to the first participant in Round 2.
                game.RoundNumber = 1;
                game.CurrentTurnIndex = game.Players.Count - 1;

                // Save the test setup to MongoDB.
                var gamesCollection =
                    _mongoDbContext.Database.GetCollection<Game>("Games");

                var gameFilter = Builders<Game>.Filter.Eq(
                    existingGame => existingGame.Id,
                    game.Id);

                var saveResult = await gamesCollection.ReplaceOneAsync(
                    gameFilter,
                    game);

                if (saveResult.MatchedCount == 0)
                {
                    return Content(
                        "Test failed: Could not save the reinforcement test setup.");
                }

                // Advance the turn and trigger the Round 2 reinforcement award.
                var awardedGame = await _gameService.AdvanceTurnAsync(
                    game.Id,
                    currentPlayer.Id);

                var awardedPlayer = awardedGame.Players.Single(
                    player => player.Id == nextPlayer.Id);

                // Verify that the player controls three countries.
                var ownedCountries = awardedGame.Countries
                    .Where(country => country.OwnerPlayerId == nextPlayer.Id)
                    .ToList();

                // Three countries should produce six reinforcement soldiers.
                bool countryCountPassed = ownedCountries.Count == 3;

                bool reinforcementAwardPassed =
                    awardedPlayer.PendingReinforcements == 6 &&
                    awardedPlayer.LastReinforcementRound == 2;

                // Remember the original soldiers in each owned country.
                var originalSoldierCounts = ownedCountries.ToDictionary(
                    country => country.CountryId,
                    country => country.Soldiers);

                // Allocate all six reinforcement soldiers.
                var allocations = new Dictionary<string, int>
        {
            { ownedCountries[0].CountryId, 2 },
            { ownedCountries[1].CountryId, 3 },
            { ownedCountries[2].CountryId, 1 }
        };

                var allocatedGame =
                    await _gameService.AllocateReinforcementsAsync(
                        game.Id,
                        nextPlayer.Id,
                        allocations);

                var allocatedPlayer = allocatedGame.Players.Single(
                    player => player.Id == nextPlayer.Id);

                // Check that every country received its allocated soldiers.
                bool soldierAllocationPassed = allocations.All(allocation =>
                {
                    var country = allocatedGame.Countries.First(
                        item => item.CountryId == allocation.Key);

                    return country.Soldiers ==
                        originalSoldierCounts[allocation.Key] + allocation.Value;
                });

                // Check that no reinforcements remain pending.
                bool pendingReinforcementsCleared =
                    allocatedPlayer.PendingReinforcements == 0;

                // Attempt to allocate the same award again.
                // This should be rejected because the pending amount is zero.
                bool duplicateAllocationRejected = false;

                try
                {
                    await _gameService.AllocateReinforcementsAsync(
                        game.Id,
                        nextPlayer.Id,
                        allocations);
                }
                catch (InvalidOperationException)
                {
                    duplicateAllocationRejected = true;
                }

                // Retrieve the saved event history from MongoDB.
                var eventsCollection =
                    _mongoDbContext.Database.GetCollection<GameEvent>("GameEvents");

                var events = await eventsCollection
                    .Find(gameEvent => gameEvent.GameId == game.Id)
                    .SortBy(gameEvent => gameEvent.SequenceNumber)
                    .ToListAsync();

                // Check that exactly one reinforcement award was recorded.
                int awardEventCount = events.Count(gameEvent =>
                    gameEvent.EventType == GameEventType.ReinforcementsAwarded &&
                    gameEvent.ActorPlayerId == nextPlayer.Id &&
                    gameEvent.RoundNumber == 2);

                // Check that the allocation event was recorded.
                bool allocationEventPassed = events.Any(gameEvent =>
                    gameEvent.EventType == GameEventType.ReinforcementsAllocated &&
                    gameEvent.ActorPlayerId == nextPlayer.Id);

                return Content(
                    $"REINFORCEMENT INTEGRATION TEST\n\n" +
                    $"Game ID: {allocatedGame.Id}\n" +
                    $"Round 2 started: {(allocatedGame.RoundNumber == 2 ? "PASSED" : "FAILED")}\n" +
                    $"Player controls three countries: {(countryCountPassed ? "PASSED" : "FAILED")}\n" +
                    $"Six reinforcements awarded: {(reinforcementAwardPassed ? "PASSED" : "FAILED")}\n" +
                    $"Soldier allocation: {(soldierAllocationPassed ? "PASSED" : "FAILED")}\n" +
                    $"Pending reinforcements cleared: {(pendingReinforcementsCleared ? "PASSED" : "FAILED")}\n" +
                    $"Duplicate allocation rejected: {(duplicateAllocationRejected ? "PASSED" : "FAILED")}\n" +
                    $"Exactly one reinforcement award event: {(awardEventCount == 1 ? "PASSED" : "FAILED")}\n" +
                    $"Allocation event recorded: {(allocationEventPassed ? "PASSED" : "FAILED")}\n\n" +
                    $"Participant: {allocatedPlayer.DisplayName}\n" +
                    $"Countries controlled: {ownedCountries.Count}\n" +
                    $"Reinforcements awarded: 6\n" +
                    $"Pending reinforcements: {allocatedPlayer.PendingReinforcements}\n" +
                    $"Last reinforcement round: {allocatedPlayer.LastReinforcementRound}"
                );
            }
            catch (Exception ex)
            {
                return Content(
                    $"REINFORCEMENT INTEGRATION TEST FAILED\n\n{ex.Message}");
            }
        }


        // Tests whether Dominara can communicate with Groq.
        public async Task<IActionResult> TestGroqConnection()
        {
            try
            {
                // Send a test message and receive the AI response.
                string response =
                    await _groqAiService.TestConnectionAsync();

                return Content(
                    "GROQ CONNECTION TEST\n\n" +
                    "Status: SUCCESS\n\n" +
                    "AI response: " + response);
            }
            catch (Exception ex)
            {
                return Content(
                    "GROQ CONNECTION TEST FAILED\n\n" +
                    ex.Message);
            }
        }


        // Tests whether Groq can generate a valid strategic decision for an NPC.
        public async Task<IActionResult> TestNpcStrategy()
        {
            try
            {
                // Retrieve countries for a new test game.
                var countries = await _countryRepository.GetActiveCountriesAsync();

                if (countries.Count < 10)
                {
                    return Content(
                        "Test failed: At least ten active countries are required.");
                }

                // Create a separate test game.
                var game = await _gameService.CreateGameAsync(
                    "TEST_NPC_STRATEGY",
                    "NPC Strategy Tester",
                    countries[0].Id);

                // Select an NPC participant for the AI test.
                var npc = game.Players.First(
                    player => player.Type == PlayerType.NPC);

                // Make the selected NPC the current participant.
                int npcIndex = game.Players.FindIndex(
                    player => player.Id == npc.Id);

                game.CurrentTurnIndex = npcIndex;
                game.RoundNumber = 2;

                // Find the country initially controlled by this NPC.
                var npcCountry = game.Countries.Single(
                    country => country.OwnerPlayerId == npc.Id);

                // Prepare a test situation with sufficient soldiers to consider attacking.
                npcCountry.Soldiers = Math.Max(npcCountry.Soldiers, 8);

                // Simulate two pending reinforcements for this second-round test.
                npc.PendingReinforcements = 2;
                npc.LastReinforcementRound = 2;
                npc.HasAttackedThisTurn = false;

                // Save the simulated test game to MongoDB.
                var gamesCollection =
                    _mongoDbContext.Database.GetCollection<Game>("Games");

                var filter = Builders<Game>.Filter.Eq(
                    existingGame => existingGame.Id,
                    game.Id);

                var saveResult = await gamesCollection.ReplaceOneAsync(
                    filter,
                    game);

                if (saveResult.MatchedCount == 0)
                {
                    return Content(
                        "Test failed: Could not save the NPC test game.");
                }

                // Ask Groq to analyse the game and generate an NPC decision.
                var decision =
                    await _npcStrategyService.GenerateTurnDecisionAsync(
                        game,
                        npc.Id);

                // Translate country IDs into readable country names.
                string GetCountryName(string countryId)
                {
                    return game.Countries.FirstOrDefault(
                        country => country.CountryId == countryId)?.CountryName
                        ?? "Not specified";
                }

                // Prepare readable reinforcement information.
                string allocationSummary =
                    decision.ReinforcementAllocations.Count == 0
                    ? "None"
                    : string.Join(
                        "\n",
                        decision.ReinforcementAllocations.Select(allocation =>
                            $"{GetCountryName(allocation.CountryId)}: " +
                            $"{allocation.Soldiers} soldiers"));

                // Prepare readable transfer information.
                string transferSummary =
                    decision.SoldierTransfers.Count == 0
                    ? "None"
                    : string.Join(
                        "\n",
                        decision.SoldierTransfers.Select(transfer =>
                            $"{GetCountryName(transfer.FromCountryId)} -> " +
                            $"{GetCountryName(transfer.ToCountryId)}: " +
                            $"{transfer.Soldiers} soldiers"));

                // Display the AI's strategic decision.
                return Content(
                    $"NPC STRATEGY TEST\n\n" +
                    $"Game ID: {game.Id}\n" +
                    $"NPC: {npc.DisplayName}\n" +
                    $"Round: {game.RoundNumber}\n\n" +

                    $"REINFORCEMENT ALLOCATION\n" +
                    $"{allocationSummary}\n" +
                    $"Reason: {decision.ReinforcementReason}\n\n" +

                    $"SOLDIER TRANSFERS\n" +
                    $"{transferSummary}\n" +
                    $"Reason: {decision.TransferReason}\n\n" +

                    $"ATTACK DECISION\n" +
                    $"Decision: {(decision.ShouldAttack ? "ATTACK" : "SKIP")}\n" +
                    $"Attacking country: " +
                    $"{GetCountryName(decision.AttackingCountryId)}\n" +
                    $"Target country: " +
                    $"{GetCountryName(decision.TargetCountryId)}\n" +
                    $"Reason: {decision.AttackReason}\n\n" +

                    "VALIDATION: PASSED\n" +
                    "The AI response was successfully converted and validated.");
            }
            catch (Exception ex)
            {
                return Content(
                    $"NPC STRATEGY TEST FAILED\n\n{ex.Message}");
            }
        }



        // Tests whether an NPC can decide to continue or stop an attack.
        public async Task<IActionResult> TestNpcAttackContinuation()
        {
            try
            {
                // Retrieve countries to create a fresh test game.
                var countries = await _countryRepository.GetActiveCountriesAsync();

                if (countries.Count < 10)
                {
                    return Content(
                        "Test failed: At least ten active countries are required.");
                }

                // Create a separate game for this AI test.
                var game = await _gameService.CreateGameAsync(
                    "TEST_NPC_ATTACK_DECISION",
                    "NPC Attack Decision Tester",
                    countries[0].Id);

                // Select an NPC to perform the test attack.
                var npc = game.Players.First(
                    player => player.Type == PlayerType.NPC);

                // Make this NPC the current participant.
                game.CurrentTurnIndex = game.Players.FindIndex(
                    player => player.Id == npc.Id);

                game.RoundNumber = 2;

                // Find the country owned by the attacking NPC.
                var attackingCountry = game.Countries.First(
                    country => country.OwnerPlayerId == npc.Id);

                // Select a country belonging to another participant.
                var defendingCountry = game.Countries.First(
                    country => country.OwnerPlayerId != npc.Id);

                // Set up the initial soldier counts before the simulated battle.
                attackingCountry.Soldiers = 8;
                defendingCountry.Soldiers = 2;

                // Start the attack using the existing battle engine.
                _battleService.StartAttack(
                    game,
                    npc.Id,
                    attackingCountry.CountryId,
                    defendingCountry.CountryId);

                // Simulate one resolved battle phase.
                // The attacker loses one soldier and the defender loses one.
                attackingCountry.Soldiers = 7;
                defendingCountry.Soldiers = 1;

                var simulatedBattleResult = new BattlePhaseResult
                {
                    AttackingCountryId = attackingCountry.CountryId,
                    DefendingCountryId = defendingCountry.CountryId,

                    AttackerDice = new List<int> { 5, 3 },
                    DefenderDice = new List<int> { 2, 6 },

                    AttackerLosses = 1,
                    DefenderLosses = 1,

                    Outcome = BattleOutcome.Ongoing,
                    IsAttackOver = false
                };

                // Ask Groq to evaluate the simulated battle and make a decision.
                var decision =
                    await _npcStrategyService.GenerateAttackContinuationDecisionAsync(
                        game,
                        simulatedBattleResult);

                // Display the AI's decision and the information it evaluated.
                return Content(
                    $"NPC ATTACK CONTINUATION TEST\n\n" +
                    $"Game ID: {game.Id}\n" +
                    $"NPC: {npc.DisplayName}\n" +
                    $"Round: {game.RoundNumber}\n\n" +

                    $"BATTLE INFORMATION\n" +
                    $"Attacking country: {attackingCountry.CountryName}\n" +
                    $"Defending country: {defendingCountry.CountryName}\n" +
                    $"Attacker dice: {string.Join(", ", simulatedBattleResult.AttackerDice)}\n" +
                    $"Defender dice: {string.Join(", ", simulatedBattleResult.DefenderDice)}\n" +
                    $"Attacker losses: {simulatedBattleResult.AttackerLosses}\n" +
                    $"Defender losses: {simulatedBattleResult.DefenderLosses}\n\n" +

                    $"SOLDIERS REMAINING\n" +
                    $"Attacking country: {attackingCountry.Soldiers}\n" +
                    $"Defending country: {defendingCountry.Soldiers}\n\n" +

                    $"AI DECISION\n" +
                    $"Decision: {(decision.ContinueAttack ? "CONTINUE ATTACK" : "STOP ATTACK")}\n" +
                    $"Explanation: {decision.Explanation}\n\n" +
                    $"AI COMMENTARY: {decision.Commentary}\n\n" +
                    $"VALIDATION: PASSED\n" +
                    "The AI returned a valid attack continuation decision."
                );
            }
            catch (Exception ex)
            {
                return Content(
                    $"NPC ATTACK CONTINUATION TEST FAILED\n\n{ex.Message}");
            }
        }



        // Tests whether an NPC can execute its AI-generated strategic plan.
        public async Task<IActionResult> TestExecuteNpcTurn()
        {
            try
            {
                // Retrieve available countries for a fresh test game.
                var countries = await _countryRepository.GetActiveCountriesAsync();

                if (countries.Count < 10)
                {
                    return Content(
                        "Test failed: At least ten active countries are required.");
                }

                // Create a separate game for the NPC execution test.
                var game = await _gameService.CreateGameAsync(
                    "TEST_NPC_TURN_EXECUTION",
                    "NPC Turn Execution Tester",
                    countries[0].Id);

                // Select an NPC participant.
                var npc = game.Players.First(
                    player => player.Type == PlayerType.NPC);

                // Make the selected NPC the current participant.
                game.CurrentTurnIndex = game.Players.FindIndex(
                    player => player.Id == npc.Id);

                // Set up a second-round scenario with two pending reinforcements.
                game.RoundNumber = 2;
                npc.PendingReinforcements = 2;
                npc.LastReinforcementRound = 2;
                npc.HasAttackedThisTurn = false;

                // Find the country initially owned by the NPC.
                var npcCountry = game.Countries.Single(
                    country => country.OwnerPlayerId == npc.Id);

                int originalSoldiers = npcCountry.Soldiers;

                // Save the test setup to MongoDB.
                var gamesCollection =
                    _mongoDbContext.Database.GetCollection<Game>("Games");

                var filter = Builders<Game>.Filter.Eq(
                    existingGame => existingGame.Id,
                    game.Id);

                var saveResult = await gamesCollection.ReplaceOneAsync(
                    filter,
                    game);

                if (saveResult.MatchedCount == 0)
                {
                    return Content(
                        "Test failed: Could not save the NPC test game.");
                }

                // Ask the NPC service to generate and execute its strategy.
                var updatedGame = await _npcTurnService.ExecuteNpcTurnAsync(
                    game.Id);

                // Retrieve the final saved game state from MongoDB.
                var savedGame = await gamesCollection
                    .Find(existingGame => existingGame.Id == game.Id)
                    .FirstOrDefaultAsync();

                if (savedGame == null)
                {
                    return Content(
                        "Test failed: The updated game could not be retrieved.");
                }

                // Retrieve the NPC's latest information.
                var savedNpc = savedGame.Players.Single(
                    player => player.Id == npc.Id);

                var savedNpcCountry = savedGame.Countries.Single(
                    country => country.CountryId == npcCountry.CountryId);

                // Retrieve the recorded game events.
                var eventsCollection =
                    _mongoDbContext.Database.GetCollection<GameEvent>("GameEvents");

                var events = await eventsCollection
                    .Find(gameEvent => gameEvent.GameId == game.Id)
                    .SortBy(gameEvent => gameEvent.SequenceNumber)
                    .ToListAsync();

                // Find the NPC decision recorded by the service.
                var npcDecisionEvent = events.FirstOrDefault(
                    gameEvent =>
                        gameEvent.EventType == GameEventType.NpcDecisionMade &&
                        gameEvent.ActorPlayerId == npc.Id);

                // Verify that the NPC's reinforcement allocation was applied.
                bool reinforcementPassed =
                    savedNpc.PendingReinforcements == 0 &&
                    savedNpcCountry.Soldiers == originalSoldiers + 2;

                // Verify that the NPC decision was recorded.
                bool decisionEventPassed = npcDecisionEvent != null;

                // Verify that the NPC either started an attack or skipped its turn.
                bool turnActionPassed =
                    savedGame.IsAttackInProgress
                        ? savedGame.ActiveAttackerPlayerId == npc.Id
                        : savedGame.Players[savedGame.CurrentTurnIndex].Id != npc.Id;

                // Verify that the game remains active.
                bool gameActivePassed =
                    savedGame.Status == GameStatus.InProgress;

                return Content(
                    $"NPC TURN EXECUTION TEST\n\n" +
                    $"Game ID: {savedGame.Id}\n" +
                    $"NPC: {savedNpc.DisplayName}\n" +
                    $"Round: {savedGame.RoundNumber}\n\n" +

                    $"Reinforcement allocation: " +
                    $"{(reinforcementPassed ? "PASSED" : "FAILED")}\n" +

                    $"NPC decision recorded: " +
                    $"{(decisionEventPassed ? "PASSED" : "FAILED")}\n" +

                    $"Attack or skip action: " +
                    $"{(turnActionPassed ? "PASSED" : "FAILED")}\n" +

                    $"Game remains active: " +
                    $"{(gameActivePassed ? "PASSED" : "FAILED")}\n\n" +

                    $"ORIGINAL SOLDIERS: {originalSoldiers}\n" +
                    $"FINAL SOLDIERS: {savedNpcCountry.Soldiers}\n" +
                    $"PENDING REINFORCEMENTS: {savedNpc.PendingReinforcements}\n" +

                    $"ATTACK IN PROGRESS: {savedGame.IsAttackInProgress}\n" +
                    $"CURRENT PARTICIPANT: " +
                    $"{savedGame.Players[savedGame.CurrentTurnIndex].DisplayName}\n\n" +

                    $"NPC DECISION:\n" +
                    $"{npcDecisionEvent?.Description ?? "No decision event found."}"
                );
            }
            catch (Exception ex)
            {
                return Content(
                    $"NPC TURN EXECUTION TEST FAILED\n\n{ex.Message}");
            }
        }



        // Tests AI-generated commentary using actual dice results
        // produced by the existing BattleService.
        public async Task<IActionResult> TestBattleCommentary()
        {
            try
            {
                // Retrieve available countries for a fresh test game.
                var countries = await _countryRepository.GetActiveCountriesAsync();

                if (countries.Count < 10)
                {
                    return Content(
                        "Test failed: At least ten active countries are required.");
                }

                // Create a separate game for the commentary test.
                var game = await _gameService.CreateGameAsync(
                    "TEST_BATTLE_COMMENTARY",
                    "Battle Commentary Tester",
                    countries[0].Id);

                // Select an NPC to act as the attacker.
                var npc = game.Players.First(
                    player => player.Type == PlayerType.NPC);

                // Make the NPC the current participant.
                game.CurrentTurnIndex = game.Players.FindIndex(
                    player => player.Id == npc.Id);

                // Find the NPC's attacking country.
                var attackingCountry = game.Countries.First(
                    country => country.OwnerPlayerId == npc.Id);

                // Find a country belonging to another participant.
                var defendingCountry = game.Countries.First(
                    country => country.OwnerPlayerId != npc.Id);

                // Set sufficient soldiers on both sides for a battle.
                attackingCountry.Soldiers = 12;
                defendingCountry.Soldiers = 4;

                // Start the attack using the actual battle engine.
                _battleService.StartAttack(
                    game,
                    npc.Id,
                    attackingCountry.CountryId,
                    defendingCountry.CountryId);

                // Generate actual random dice rolls and apply soldier losses.
                var battleResult = _battleService.ResolveBattlePhase(game);

                // Ask Groq to describe the actual battle results.
                string commentary =
                    await _battleCommentaryService.GenerateCommentaryAsync(
                        game,
                        battleResult);

                // Display the actual battle results and generated commentary.
                return Content(
                    $"BATTLE COMMENTARY TEST\n\n" +
                    $"Game ID: {game.Id}\n" +
                    $"NPC: {npc.DisplayName}\n" +
                    $"Round: {game.RoundNumber}\n\n" +

                    $"BATTLE\n" +
                    $"Attacking country: {attackingCountry.CountryName}\n" +
                    $"Defending country: {defendingCountry.CountryName}\n\n" +

                    $"DICE RESULTS\n" +
                    $"Attacker: {string.Join(", ", battleResult.AttackerDice)}\n" +
                    $"Defender: {string.Join(", ", battleResult.DefenderDice)}\n\n" +

                    $"SOLDIER LOSSES\n" +
                    $"Attacker losses: {battleResult.AttackerLosses}\n" +
                    $"Defender losses: {battleResult.DefenderLosses}\n\n" +

                    $"REMAINING SOLDIERS\n" +
                    $"{attackingCountry.CountryName}: {attackingCountry.Soldiers}\n" +
                    $"{defendingCountry.CountryName}: {defendingCountry.Soldiers}\n\n" +

                    $"BATTLE OUTCOME: {battleResult.Outcome}\n\n" +

                    $"AI-GENERATED BATTLE COMMENTARY\n" +
                    $"{commentary}\n\n" +

                    "VALIDATION: PASSED\n" +
                    "The commentary was generated using actual battle results."
                );
            }
            catch (Exception ex)
            {
                return Content(
                    $"BATTLE COMMENTARY TEST FAILED\n\n{ex.Message}");
            }
        }



        // Tests whether an NPC can automatically resolve an entire attack.
        public async Task<IActionResult> TestResolveNpcAttack()
        {
            try
            {
                // Retrieve countries for a fresh test game.
                var countries = await _countryRepository.GetActiveCountriesAsync();

                if (countries.Count < 10)
                {
                    return Content(
                        "Test failed: At least ten active countries are required.");
                }

                // Create a separate game for this integration test.
                var game = await _gameService.CreateGameAsync(
                    "TEST_NPC_AUTOMATIC_BATTLE",
                    "NPC Automatic Battle Tester",
                    countries[0].Id);

                // Select an NPC participant.
                var npc = game.Players.First(
                    player => player.Type == PlayerType.NPC);

                // Make the NPC the current participant.
                game.CurrentTurnIndex = game.Players.FindIndex(
                    player => player.Id == npc.Id);

                game.RoundNumber = 2;

                // Find the NPC's attacking country.
                var attackingCountry = game.Countries.First(
                    country => country.OwnerPlayerId == npc.Id);

                // Select a country belonging to another participant.
                var defendingCountry = game.Countries.First(
                    country => country.OwnerPlayerId != npc.Id);

                // Give both countries sufficient soldiers for a longer battle.
                attackingCountry.Soldiers = 20;
                defendingCountry.Soldiers = 20;

                // Start the attack using the existing battle engine.
                _battleService.StartAttack(
                    game,
                    npc.Id,
                    attackingCountry.CountryId,
                    defendingCountry.CountryId);

                // Save the active battle state to MongoDB.
                var gamesCollection =
                    _mongoDbContext.Database.GetCollection<Game>("Games");

                var filter = Builders<Game>.Filter.Eq(
                    existingGame => existingGame.Id,
                    game.Id);

                var saveResult = await gamesCollection.ReplaceOneAsync(
                    filter,
                    game);

                if (saveResult.MatchedCount == 0)
                {
                    return Content(
                        "Test failed: Could not save the active NPC battle.");
                }

              
                // Let the NPC automatically resolve its attack.
                await _npcTurnService.ResolveNpcAttackAsync(game.Id);

                // Retrieve the final saved game from MongoDB.
                var savedGame = await gamesCollection
                    .Find(existingGame => existingGame.Id == game.Id)
                    .FirstOrDefaultAsync();

                if (savedGame == null)
                {
                    return Content(
                        "Test failed: Updated game could not be retrieved.");
                }

                // Retrieve the actual battle and decision events.
                var eventsCollection =
                    _mongoDbContext.Database.GetCollection<GameEvent>("GameEvents");

                var events = await eventsCollection
                    .Find(gameEvent => gameEvent.GameId == game.Id)
                    .SortBy(gameEvent => gameEvent.SequenceNumber)
                    .ToListAsync();

                var battleEvents = events.Where(
                    gameEvent =>
                        gameEvent.EventType == GameEventType.BattleResolved)
                    .ToList();

                var npcDecisionEvents = events.Where(
                    gameEvent =>
                        gameEvent.EventType == GameEventType.NpcDecisionMade &&
                        gameEvent.ActorPlayerId == npc.Id)
                    .ToList();

                // Check whether battle commentary was successfully recorded.
                bool commentaryPassed = battleEvents.Count > 0 &&
                    battleEvents.All(gameEvent =>
                        gameEvent.Details.Contains("commentary") &&
                        !string.IsNullOrWhiteSpace(
                            gameEvent.Details["commentary"].AsString));

                // Check that the attack has ended.
                bool attackCompleted =
                    !savedGame.IsAttackInProgress &&
                    savedGame.ActiveAttackerPlayerId == null;

                // Check that control has moved away from the NPC.
                string nextParticipant =
                    savedGame.Players[savedGame.CurrentTurnIndex].DisplayName;

                bool turnAdvanced =
                    savedGame.Players[savedGame.CurrentTurnIndex].Id != npc.Id;

                // Check whether the defending country was conquered.
                var finalDefendingCountry = savedGame.Countries.First(
                    country => country.CountryId == defendingCountry.CountryId);

                bool conquestPassed =
                    finalDefendingCountry.OwnerPlayerId == npc.Id;

                // Check whether a conquest event was recorded when conquest occurred.
                bool conquestEventPassed = !conquestPassed ||
                    events.Any(gameEvent =>
                        gameEvent.EventType == GameEventType.CountryConquered);

                // Display the battle commentary stored in MongoDB.
                string commentarySummary = string.Join(
                    "\n\n",
                    battleEvents.Select(gameEvent =>
                        $"Phase {gameEvent.Details["phaseNumber"]}: " +
                        $"{gameEvent.Description} " +
                        $"[Source: {gameEvent.Details["commentarySource"]}]"));

                return Content(
                    $"NPC AUTOMATIC BATTLE TEST\n\n" +
                    $"Game ID: {savedGame.Id}\n" +
                    $"NPC: {npc.DisplayName}\n" +
                    $"Attacking country: {attackingCountry.CountryName}\n" +
                    $"Defending country: {defendingCountry.CountryName}\n\n" +

                    $"Battle phases recorded: {battleEvents.Count}\n" +
                    $"Battle commentary recorded: " +
                    $"{(commentaryPassed ? "PASSED" : "FAILED")}\n" +
                    $"NPC decision events: {npcDecisionEvents.Count}\n" +
                    $"Attack completed: " +
                    $"{(attackCompleted ? "PASSED" : "FAILED")}\n" +
                    $"Turn advanced: " +
                    $"{(turnAdvanced ? "PASSED" : "FAILED")}\n" +
                    $"Conquest check: " +
                    $"{(conquestPassed ? "COUNTRY CONQUERED" : "NOT CONQUERED")}\n" +
                    $"Conquest event check: " +
                    $"{(conquestEventPassed ? "PASSED" : "FAILED")}\n\n" +

                    $"NEXT PARTICIPANT: {nextParticipant}\n\n" +

                    $"BATTLE COMMENTARY\n\n{commentarySummary}"
                );
            }
            catch (Exception ex)
            {
                return Content(
                    $"NPC AUTOMATIC BATTLE TEST FAILED\n\n{ex.Message}");
            }
        }



        // Tests a complete NPC turn, starting with its strategic decision.
        public async Task<IActionResult> TestCompleteNpcTurn()
        {
            try
            {
                // Retrieve available countries for a fresh test game.
                var countries = await _countryRepository.GetActiveCountriesAsync();

                if (countries.Count < 10)
                {
                    return Content(
                        "Test failed: At least ten active countries are required.");
                }

                // Create a separate game for the complete NPC turn test.
                var game = await _gameService.CreateGameAsync(
                    "TEST_COMPLETE_NPC_TURN",
                    "Complete NPC Turn Tester",
                    countries[0].Id);

                // Select an NPC participant.
                var npc = game.Players.First(
                    player => player.Type == PlayerType.NPC);

                // Make the NPC the current participant.
                game.CurrentTurnIndex = game.Players.FindIndex(
                    player => player.Id == npc.Id);

                // Prepare a Round 2 test scenario.
                game.RoundNumber = 2;
                npc.PendingReinforcements = 2;
                npc.LastReinforcementRound = 2;
                npc.HasAttackedThisTurn = false;

                // Give the NPC enough soldiers to consider an attack.
                var npcCountry = game.Countries.Single(
                    country => country.OwnerPlayerId == npc.Id);

                npcCountry.Soldiers = Math.Max(npcCountry.Soldiers, 12);

                // Give opponents one soldier each to create potential
                // opportunities for the NPC to attack.
                foreach (var enemyCountry in game.Countries.Where(
                    country => country.OwnerPlayerId != npc.Id))
                {
                    enemyCountry.Soldiers = 1;
                }

                // Save the test setup to MongoDB.
                var gamesCollection =
                    _mongoDbContext.Database.GetCollection<Game>("Games");

                var filter = Builders<Game>.Filter.Eq(
                    existingGame => existingGame.Id,
                    game.Id);

                var saveResult = await gamesCollection.ReplaceOneAsync(
                    filter,
                    game);

                if (saveResult.MatchedCount == 0)
                {
                    return Content(
                        "Test failed: Could not save the NPC test game.");
                }

                // Step 1: Let the NPC generate and execute its strategic plan.
                var strategyResult =
                    await _npcTurnService.ExecuteNpcTurnAsync(game.Id);

                // Check whether the NPC decided to start an attack.
                bool attackStarted = strategyResult.IsAttackInProgress;

                // Step 2: Automatically resolve the attack if one was started.
                if (attackStarted)
                {
                    await _npcTurnService.ResolveNpcAttackAsync(game.Id);
                }

                // Step 3: Retrieve the final saved game from MongoDB.
                var savedGame = await gamesCollection
                    .Find(existingGame => existingGame.Id == game.Id)
                    .FirstOrDefaultAsync();

                if (savedGame == null)
                {
                    return Content(
                        "Test failed: Updated game could not be retrieved.");
                }

                // Retrieve the NPC's final information.
                var savedNpc = savedGame.Players.Single(
                    player => player.Id == npc.Id);

                // Retrieve all recorded game events.
                var eventsCollection =
                    _mongoDbContext.Database.GetCollection<GameEvent>("GameEvents");

                var events = await eventsCollection
                    .Find(gameEvent => gameEvent.GameId == game.Id)
                    .SortBy(gameEvent => gameEvent.SequenceNumber)
                    .ToListAsync();

                // Find the original strategic decision.
                var initialDecisionEvent = events.FirstOrDefault(
                    gameEvent =>
                        gameEvent.EventType == GameEventType.NpcDecisionMade &&
                        gameEvent.ActorPlayerId == npc.Id &&
                        gameEvent.Details.Contains("shouldAttack"));

                // Retrieve battle and continuation decision events.
                var battleEvents = events.Where(
                    gameEvent =>
                        gameEvent.EventType == GameEventType.BattleResolved)
                    .ToList();

                var npcDecisionEvents = events.Where(
                    gameEvent =>
                        gameEvent.EventType == GameEventType.NpcDecisionMade &&
                        gameEvent.ActorPlayerId == npc.Id)
                    .ToList();

                // Check that reinforcements were allocated and recorded.
                bool reinforcementEventPassed = events.Any(
                    gameEvent =>
                        gameEvent.EventType ==
                            GameEventType.ReinforcementsAllocated &&
                        gameEvent.ActorPlayerId == npc.Id);

                bool reinforcementCleared =
                    savedNpc.PendingReinforcements == 0;

                // Check that the original NPC strategic decision was recorded.
                bool initialDecisionPassed =
                    initialDecisionEvent != null;

                // Check that all recorded battle phases have commentary.
                bool commentaryPassed =
                    battleEvents.All(gameEvent =>
                        gameEvent.Details.Contains("commentary") &&
                        !string.IsNullOrWhiteSpace(
                            gameEvent.Details["commentary"].AsString));

                // Check that the attack has been cleared.
                bool attackCompleted =
                    !savedGame.IsAttackInProgress;

                // Check that the next participant has received the turn.
                bool turnAdvanced =
                    savedGame.Players[savedGame.CurrentTurnIndex].Id != npc.Id;

                // Check that the game is still active.
                bool gameActive =
                    savedGame.Status == GameStatus.InProgress;

                // Display the initial strategic decision.
                string initialDecision = initialDecisionEvent == null
                    ? "Not recorded"
                    : initialDecisionEvent.Details["shouldAttack"].AsBoolean
                        ? "ATTACK"
                        : "SKIP";

                string initialReason = initialDecisionEvent == null
                    ? "No explanation recorded."
                    : initialDecisionEvent.Details["attackReason"].AsString;

                // Retrieve all NPC decision explanations.
                string decisionSummary = npcDecisionEvents.Count == 0
                    ? "No NPC decisions recorded."
                    : string.Join(
                        "\n\n",
                        npcDecisionEvents.Select(
                            gameEvent => gameEvent.Description));

                // Retrieve all actual battle commentary entries.
                string commentarySummary = battleEvents.Count == 0
                    ? "No battle occurred because the NPC skipped its turn."
                    : string.Join(
                        "\n\n",
                        battleEvents.Select(gameEvent =>
                            $"Phase {gameEvent.Details["phaseNumber"]}: " +
                            $"{gameEvent.Description} " +
                            $"[Source: {gameEvent.Details["commentarySource"]}]"));

                return Content(
                    $"COMPLETE NPC TURN TEST\n\n" +
                    $"Game ID: {savedGame.Id}\n" +
                    $"NPC: {savedNpc.DisplayName}\n" +
                    $"Round: {savedGame.RoundNumber}\n\n" +

                    $"REINFORCEMENT ALLOCATION: " +
                    $"{(reinforcementEventPassed && reinforcementCleared ? "PASSED" : "FAILED")}\n" +

                    $"INITIAL STRATEGIC DECISION: " +
                    $"{(initialDecisionPassed ? "PASSED" : "FAILED")}\n" +

                    $"NPC ATTACK DECISION: {initialDecision}\n" +
                    $"Attack explanation: {initialReason}\n\n" +

                    $"BATTLE PHASES RECORDED: {battleEvents.Count}\n" +

                    $"BATTLE COMMENTARY: " +
                    $"{(commentaryPassed ? "PASSED" : "FAILED")}\n" +

                    $"ATTACK COMPLETED OR SKIPPED: " +
                    $"{(attackCompleted ? "PASSED" : "FAILED")}\n" +

                    $"TURN ADVANCED: " +
                    $"{(turnAdvanced ? "PASSED" : "FAILED")}\n" +

                    $"GAME REMAINS ACTIVE: " +
                    $"{(gameActive ? "PASSED" : "FAILED")}\n\n" +

                    $"PENDING REINFORCEMENTS: {savedNpc.PendingReinforcements}\n" +
                    $"NEXT PARTICIPANT: " +
                    $"{savedGame.Players[savedGame.CurrentTurnIndex].DisplayName}\n\n" +

                    $"NPC DECISIONS AND EXPLANATIONS\n\n" +
                    $"{decisionSummary}\n\n" +

                    $"BATTLE COMMENTARY\n\n" +
                    $"{commentarySummary}"
                );
            }
            catch (Exception ex)
            {
                return Content(
                    $"COMPLETE NPC TURN TEST FAILED\n\n{ex.Message}");
            }

        }


        // Tests NPC simulation and verifies that it stops at the human turn.
        public async Task<IActionResult> TestNpcSimulation()
        {
            try
            {
                // Retrieve countries for a fresh test game.
                var countries = await _countryRepository.GetActiveCountriesAsync();

                if (countries.Count < 10)
                {
                    return Content(
                        "Test failed: At least ten active countries are required.");
                }

                // Create a separate test game.
                var game = await _gameService.CreateGameAsync(
                    "TEST_NPC_SIMULATION",
                    "NPC Simulation Tester",
                    countries[0].Id);

                // Identify the human participant.
                var humanPlayer = game.Players.Single(
                    player => player.Type == PlayerType.Human);

                int humanIndex = game.Players.FindIndex(
                    player => player.Id == humanPlayer.Id);

                // Select the NPC immediately before the human in turn order.
                // This lets us test whether simulation stops at the human turn.
                int npcIndex =
                    (humanIndex + game.Players.Count - 1) % game.Players.Count;

                var npc = game.Players[npcIndex];

                // Make sure the selected participant is an active NPC.
                if (npc.Type != PlayerType.NPC || npc.IsEliminated)
                {
                    return Content(
                        "Test failed: Could not identify an eligible NPC.");
                }

                // Prepare a Round 2 test scenario.
                game.RoundNumber = 2;
                game.CurrentTurnIndex = npcIndex;

                npc.PendingReinforcements = 2;
                npc.LastReinforcementRound = 2;
                npc.HasAttackedThisTurn = false;

                // Give the NPC enough soldiers to consider an attack.
                var npcCountry = game.Countries.Single(
                    country => country.OwnerPlayerId == npc.Id);

                npcCountry.Soldiers = 20;

                // Keep the human country strongly defended so that
                // another NPC country is a more attractive target.
                var humanCountry = game.Countries.Single(
                    country => country.OwnerPlayerId == humanPlayer.Id);

                humanCountry.Soldiers = 100;

                // Make the remaining NPC countries weak potential targets.
                foreach (var enemyCountry in game.Countries.Where(
                    country =>
                        country.OwnerPlayerId != npc.Id &&
                        country.OwnerPlayerId != humanPlayer.Id))
                {
                    enemyCountry.Soldiers = 1;
                }

                // Save the prepared test game to MongoDB.
                var gamesCollection =
                    _mongoDbContext.Database.GetCollection<Game>("Games");

                var filter = Builders<Game>.Filter.Eq(
                    existingGame => existingGame.Id,
                    game.Id);

                var saveResult = await gamesCollection.ReplaceOneAsync(
                    filter,
                    game);

                if (saveResult.MatchedCount == 0)
                {
                    return Content(
                        "Test failed: Could not save the simulation test game.");
                }

                // Process the NPC's turn through the simulation service.
                var simulationResult =
                    await _npcSimulationService.ProcessNextNpcTurnAsync(game.Id);

                // Call the service again to verify that it recognises
                // the human player's turn and does not process another NPC.
                var humanTurnCheck =
                    await _npcSimulationService.ProcessNextNpcTurnAsync(game.Id);

                // Retrieve the final saved game from MongoDB.
                var savedGame = await gamesCollection
                    .Find(existingGame => existingGame.Id == game.Id)
                    .FirstOrDefaultAsync();

                if (savedGame == null)
                {
                    return Content(
                        "Test failed: Could not retrieve the updated game.");
                }

                // Retrieve the game events.
                var eventsCollection =
                    _mongoDbContext.Database.GetCollection<GameEvent>("GameEvents");

                var events = await eventsCollection
                    .Find(gameEvent => gameEvent.GameId == game.Id)
                    .SortBy(gameEvent => gameEvent.SequenceNumber)
                    .ToListAsync();

                // Verify that the NPC completed one turn.
                bool npcTurnPassed =
                    simulationResult.ProcessedNpcTurn &&
                    simulationResult.ProcessedNpcPlayerId == npc.Id;

                // Verify that the NPC's reinforcements were allocated.
                bool reinforcementPassed =
                    savedGame.Players.Single(
                        player => player.Id == npc.Id).PendingReinforcements == 0;

                bool allocationEventPassed = events.Any(
                    gameEvent =>
                        gameEvent.EventType == GameEventType.ReinforcementsAllocated &&
                        gameEvent.ActorPlayerId == npc.Id);

                // Verify that the original strategic decision was recorded.
                bool decisionEventPassed = events.Any(
                    gameEvent =>
                        gameEvent.EventType == GameEventType.NpcDecisionMade &&
                        gameEvent.ActorPlayerId == npc.Id &&
                        gameEvent.Details.Contains("shouldAttack"));

                // Verify that the next participant is the human player.
                bool humanTurnPassed =
                    simulationResult.IsHumanTurn &&
                    savedGame.Players[savedGame.CurrentTurnIndex].Id ==
                        humanPlayer.Id;

                // Verify that a second simulation request does not
                // process another NPC while the human player's turn is active.
                bool simulationStoppedPassed =
                    !humanTurnCheck.ProcessedNpcTurn &&
                    humanTurnCheck.IsHumanTurn &&
                    humanTurnCheck.Game.Players[
                        humanTurnCheck.Game.CurrentTurnIndex].Id ==
                            humanPlayer.Id;

                // Verify that the game remains active.
                bool gameActivePassed =
                    savedGame.Status == GameStatus.InProgress;

                // Retrieve battle events and commentary.
                var battleEvents = events.Where(
                    gameEvent =>
                        gameEvent.EventType == GameEventType.BattleResolved)
                    .ToList();

                string battleSummary = battleEvents.Count == 0
                    ? "The NPC skipped its attack."
                    : $"{battleEvents.Count} battle phase(s) recorded.";

                return Content(
                    $"NPC SIMULATION INTEGRATION TEST\n\n" +
                    $"Game ID: {savedGame.Id}\n" +
                    $"NPC: {npc.DisplayName}\n" +
                    $"Human player: {humanPlayer.DisplayName}\n\n" +

                    $"NPC completed turn: " +
                    $"{(npcTurnPassed ? "PASSED" : "FAILED")}\n" +

                    $"Reinforcements allocated: " +
                    $"{(reinforcementPassed && allocationEventPassed ? "PASSED" : "FAILED")}\n" +

                    $"Strategic decision recorded: " +
                    $"{(decisionEventPassed ? "PASSED" : "FAILED")}\n" +

                    $"Battle execution: {battleSummary}\n" +

                    $"Human player received turn: " +
                    $"{(humanTurnPassed ? "PASSED" : "FAILED")}\n" +

                    $"Simulation stopped at human turn: " +
                    $"{(simulationStoppedPassed ? "PASSED" : "FAILED")}\n" +

                    $"Game remains active: " +
                    $"{(gameActivePassed ? "PASSED" : "FAILED")}\n\n" +

                    $"CURRENT PARTICIPANT: " +
                    $"{savedGame.Players[savedGame.CurrentTurnIndex].DisplayName}\n\n" +

                    $"SIMULATION MESSAGE:\n{simulationResult.Message}"
                );
            }
            catch (Exception ex)
            {
                return Content(
                    $"NPC SIMULATION TEST FAILED\n\n{ex.Message}");
            }
        }



        // Tests whether multiple NPCs can play consecutively
        // before the simulation stops at the human player's turn.
        public async Task<IActionResult> TestNpcSimulationMultipleTurns()
        {
            try
            {
                // Retrieve available countries for a new test game.
                var countries = await _countryRepository.GetActiveCountriesAsync();

                if (countries.Count < 10)
                {
                    return Content(
                        "Test failed: At least ten active countries are required.");
                }

                // Create a fresh game.
                var game = await _gameService.CreateGameAsync(
                    "TEST_MULTIPLE_NPC_TURNS",
                    "Multiple NPC Simulation Tester",
                    countries[0].Id);

                // Identify the human participant.
                var humanPlayer = game.Players.Single(
                    player => player.Type == PlayerType.Human);

                int humanIndex = game.Players.FindIndex(
                    player => player.Id == humanPlayer.Id);

                // Identify the two NPCs immediately before the human
                // participant in the turn order.
                int firstNpcIndex =
                    (humanIndex + game.Players.Count - 2) % game.Players.Count;

                int secondNpcIndex =
                    (humanIndex + game.Players.Count - 1) % game.Players.Count;

                var firstNpc = game.Players[firstNpcIndex];
                var secondNpc = game.Players[secondNpcIndex];

                // Ensure that both selected participants are eligible NPCs.
                if (firstNpc.Type != PlayerType.NPC ||
                    secondNpc.Type != PlayerType.NPC ||
                    firstNpc.IsEliminated ||
                    secondNpc.IsEliminated)
                {
                    return Content(
                        "Test failed: Could not identify two active NPC participants.");
                }

                // Prepare a Round 2 scenario.
                game.RoundNumber = 2;
                game.CurrentTurnIndex = firstNpcIndex;

                firstNpc.PendingReinforcements = 2;
                firstNpc.LastReinforcementRound = 2;

                firstNpc.HasAttackedThisTurn = false;
                secondNpc.HasAttackedThisTurn = false;

                // Find the countries controlled by the two NPCs.
                var firstNpcCountry = game.Countries.Single(
                    country => country.OwnerPlayerId == firstNpc.Id);

                var secondNpcCountry = game.Countries.Single(
                    country => country.OwnerPlayerId == secondNpc.Id);

                var humanCountry = game.Countries.Single(
                    country => country.OwnerPlayerId == humanPlayer.Id);

                // Give the NPCs and human player sufficient military strength.
                // This protects the second NPC and human country from being
                // easy targets during this integration test.
                firstNpcCountry.Soldiers = 20;
                secondNpcCountry.Soldiers = 100;
                humanCountry.Soldiers = 100;

                // Give the remaining countries weak defences.
                foreach (var country in game.Countries.Where(
                    country =>
                        country.OwnerPlayerId != firstNpc.Id &&
                        country.OwnerPlayerId != secondNpc.Id &&
                        country.OwnerPlayerId != humanPlayer.Id))
                {
                    country.Soldiers = 1;
                }

                // Save the prepared test game to MongoDB.
                var gamesCollection =
                    _mongoDbContext.Database.GetCollection<Game>("Games");

                var filter = Builders<Game>.Filter.Eq(
                    existingGame => existingGame.Id,
                    game.Id);

                var saveResult = await gamesCollection.ReplaceOneAsync(
                    filter,
                    game);

                if (saveResult.MatchedCount == 0)
                {
                    return Content(
                        "Test failed: Could not save the simulation test game.");
                }

                // Store the NPCs that successfully complete their turns.
                var processedNpcIds = new List<string>();
                var processedNpcNames = new List<string>();

                NpcSimulationResult? lastResult = null;

                // Process NPC turns one at a time.
                // Stop automatically when the human player gets the turn.
                for (int i = 0; i < game.Players.Count - 1; i++)
                {
                    lastResult =
                        await _npcSimulationService.ProcessNextNpcTurnAsync(
                            game.Id);

                    // Record the NPC that was processed.
                    if (lastResult.ProcessedNpcTurn)
                    {
                        processedNpcIds.Add(
                            lastResult.ProcessedNpcPlayerId!);

                        processedNpcNames.Add(
                            lastResult.ProcessedNpcDisplayName!);
                    }

                    // Stop if the human player receives the turn or the
                    // game has been completed.
                    if (lastResult.IsHumanTurn ||
                        lastResult.IsGameCompleted ||
                        !lastResult.ProcessedNpcTurn)
                    {
                        break;
                    }
                }

                if (lastResult == null)
                {
                    return Content(
                        "Test failed: No NPC simulation was performed.");
                }

                // Retrieve the final saved game.
                var savedGame = await gamesCollection
                    .Find(existingGame => existingGame.Id == game.Id)
                    .FirstOrDefaultAsync();

                if (savedGame == null)
                {
                    return Content(
                        "Test failed: Could not retrieve the updated game.");
                }

                // Retrieve the saved game events.
                var eventsCollection =
                    _mongoDbContext.Database.GetCollection<GameEvent>("GameEvents");

                var events = await eventsCollection
                    .Find(gameEvent => gameEvent.GameId == game.Id)
                    .SortBy(gameEvent => gameEvent.SequenceNumber)
                    .ToListAsync();

                // Identify the initial strategic decisions recorded for each NPC.
                var initialDecisionIds = events
                    .Where(gameEvent =>
                        gameEvent.EventType == GameEventType.NpcDecisionMade &&
                        gameEvent.Details.Contains("shouldAttack"))
                    .Select(gameEvent => gameEvent.ActorPlayerId)
                    .ToHashSet();

                // Check that every NPC that completed a turn had its decision recorded.
                bool decisionsRecorded =
                    processedNpcIds.Count >= 2 &&
                    processedNpcIds.All(id => initialDecisionIds.Contains(id));

                // Check that both NPCs received and allocated their reinforcements.
                bool firstAllocationPassed = events.Any(
                    gameEvent =>
                        gameEvent.EventType ==
                            GameEventType.ReinforcementsAllocated &&
                        gameEvent.ActorPlayerId == firstNpc.Id);

                bool secondAllocationPassed = events.Any(
                    gameEvent =>
                        gameEvent.EventType ==
                            GameEventType.ReinforcementsAllocated &&
                        gameEvent.ActorPlayerId == secondNpc.Id);

                // Verify that the human player received the turn.
                bool humanTurnPassed =
                    lastResult.IsHumanTurn &&
                    savedGame.Players[savedGame.CurrentTurnIndex].Id ==
                        humanPlayer.Id;

                // Make one additional simulation request.
                // It should not process another NPC while the human is playing.
                var stopCheck =
                    await _npcSimulationService.ProcessNextNpcTurnAsync(game.Id);

                bool simulationStoppedPassed =
                    !stopCheck.ProcessedNpcTurn &&
                    stopCheck.IsHumanTurn;

                // Retrieve battle events and verify that commentary was recorded.
                var battleEvents = events.Where(
                    gameEvent =>
                        gameEvent.EventType == GameEventType.BattleResolved)
                    .ToList();

                bool commentaryPassed = battleEvents.All(gameEvent =>
                    gameEvent.Details.Contains("commentary") &&
                    !string.IsNullOrWhiteSpace(
                        gameEvent.Details["commentary"].AsString));

                // Check that the game is still active.
                bool gameActivePassed =
                    savedGame.Status == GameStatus.InProgress;

                return Content(
                    $"MULTIPLE NPC SIMULATION TEST\n\n" +

                    $"Game ID: {savedGame.Id}\n" +
                    $"Human player: {humanPlayer.DisplayName}\n" +
                    $"NPC turns processed: {processedNpcIds.Count}\n\n" +

                    $"NPCs PROCESSED\n" +
                    $"{string.Join(", ", processedNpcNames)}\n\n" +

                    $"First NPC reinforcement allocation: " +
                    $"{(firstAllocationPassed ? "PASSED" : "FAILED")}\n" +

                    $"Second NPC reinforcement allocation: " +
                    $"{(secondAllocationPassed ? "PASSED" : "FAILED")}\n" +

                    $"NPC strategic decisions recorded: " +
                    $"{(decisionsRecorded ? "PASSED" : "FAILED")}\n" +

                    $"Battle phases recorded: {battleEvents.Count}\n" +

                    $"Battle commentary recording: " +
                    $"{(commentaryPassed ? "PASSED" : "FAILED")}\n" +

                    $"Human player received the turn: " +
                    $"{(humanTurnPassed ? "PASSED" : "FAILED")}\n" +

                    $"Simulation stopped at human turn: " +
                    $"{(simulationStoppedPassed ? "PASSED" : "FAILED")}\n" +

                    $"Game remains active: " +
                    $"{(gameActivePassed ? "PASSED" : "FAILED")}\n\n" +

                    $"CURRENT PARTICIPANT: " +
                    $"{savedGame.Players[savedGame.CurrentTurnIndex].DisplayName}\n\n" +

                    $"SIMULATION MESSAGE:\n{lastResult.Message}"
                );
            }
            catch (Exception ex)
            {
                return Content(
                    $"MULTIPLE NPC SIMULATION TEST FAILED\n\n{ex.Message}");
            }
        }


        public IActionResult Privacy()
        {
            return View();
        }

        // Temporarily tests whether the application can communicate with MongoDB.
        public async Task<IActionResult> TestDatabase()
        {
            try
            {
                // Ask MongoDB to retrieve the names of all collections.
                var collections = await _mongoDbContext.Database
                    .ListCollectionNames()
                    .ToListAsync();

                // Display the collection names in the browser.
                return Content(
                    "MongoDB connection successful!\nCollections found:\n" +
                    string.Join("\n", collections)
                );
            }
            catch (Exception)
            {
                // Display a simple error message if the connection fails.
                return Content(
                    "MongoDB connection failed. Please check your connection settings."
                );
            }
        }


        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
