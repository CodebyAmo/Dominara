
namespace Dominara.Models
{
    // Contains the result of processing one NPC simulation step.
    public class NpcSimulationResult
    {
        // Contains the latest saved game state.
        public Game Game { get; set; } = new();

        // Indicates whether an NPC turn was actually processed.
        public bool ProcessedNpcTurn { get; set; }

        // Identifies the NPC that was processed.
        public string? ProcessedNpcPlayerId { get; set; }

        // Stores the NPC's display name.
        public string? ProcessedNpcDisplayName { get; set; }

        // Indicates whether one battle phase was processed.
        public bool ProcessedBattlePhase { get; set; }

        // Indicates whether an NPC has just started an attack.
        public bool AttackStarted { get; set; }

        // Indicates whether an attack is still active.
        public bool AttackStillInProgress { get; set; }

        // Identifies the type of simulation step that occurred.
        public string StepType { get; set; } = string.Empty;

        // Contains the new events generated during this simulation step.
        public List<GameEvent> NewEvents { get; set; } = new();

        // Indicates whether the human participant now has the turn.
        public bool IsHumanTurn { get; set; }

        // Indicates whether the game has been completed.
        public bool IsGameCompleted { get; set; }

        // Provides a readable explanation of the simulation result.
        public string Message { get; set; } = string.Empty;
    }
}

