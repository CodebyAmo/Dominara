// Import the namespace containing the Country model.
using Dominara.Models;
using System.Reflection.Metadata;


// Handles the calculation of starting soldiers based on population.
namespace Dominara.Services
{
    public class SoldierCalculationService
    {

        public int CalculateStartingSoldiers(long population)
        {
            // Prevent invalid population values from being processed.
            if (population < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(population),
                    "Population cannot be negative.");
            }

            // Assign soldiers according to the population thresholds.
            if (population <= 5_000_000)
                return 1;

            if (population <= 10_000_000)
                return 2;

            if (population <= 25_000_000)
                return 3;

            if (population <= 50_000_000)
                return 4;

            if (population <= 75_000_000)
                return 5;

            if (population <= 100_000_000)
                return 6;

            if (population <= 125_000_000)
                return 7;

            if (population <= 150_000_000)
                return 8;

            // Populations above 150 million receive 9 soldiers.
            return 9;
        }

    }
}
