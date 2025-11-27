using System;
using System.Collections.Generic;
using System.Linq;

namespace Best_Worst_Of_Options
{
    public static class Greeks
    // Classe statique qui calcule les grecs des options
    // notamment le delta par la methode pathwise (delta global et delta vectoriel)
    {
        public static double Delta(Option option, int nbSimulations = 10000)
        // Methode static qui calcule le delta avec une methode Pathwise
        // delta = E[dPayoff/dS0] * discount
        {
            // Simuler les trajectoires
            var paths = MonteCarlo.MonteCarloSimulations(
                option.Underlyings,
                option.PricingDate,
                option.MaturityDate,
                nbSimulations,
                option.Rate
            );
            // Dernier jour
            int lastDay = paths[option.Underlyings[0]].GetLength(1) - 1;
            // Tableau des deltas par simulation
            double[] deltas = new double[nbSimulations];

            // Boucle sur les simulations
            for (int p = 0; p < nbSimulations; p++)
            {
                // Recupere les prix finaux (simules)
                Dictionary<Stock, double> finalPrices = new();
                foreach (var s in option.Underlyings)
                    finalPrices[s] = paths[s][p, lastDay];

                // Selection du sous jacent Best-of / Worst-of
                var selected = option.PayoffType == PayoffType.BestOf
                    ? finalPrices.OrderByDescending(x => x.Value).First().Key
                    : finalPrices.OrderBy(x => x.Value).First().Key;

                double ST = finalPrices[selected];

                // Prix initial S0 du sous-jacent selectionne (historique)
                double S0 = selected.HistoricalPrices
                    .OrderBy(h => h.Key)
                    .Last().Value;

                // dPayoff/dST selon Call / Put
                double dPayoff_dST = DerivativePayoff(option, ST);

                // Pathwise derivative dST/dS0 = ST / S0
                double dST_dS0 = ST / S0;

                deltas[p] = dPayoff_dST * dST_dS0;
            }
            // Moyenne et actualisation
            return Math.Exp(-option.Rate * option.TimeToMaturity) * deltas.Average();
        }


    public static Dictionary<Stock, double> DeltaVector(Option option, int nbSimulations = 10000)
    // Methode static qui calcule le delta vectoriel (multi actifs)
    {
        // Simuler les trajectoires
        var paths = MonteCarlo.MonteCarloSimulations(
            option.Underlyings,
            option.PricingDate,
            option.MaturityDate,
            nbSimulations,
            option.Rate
        );
        // Dernier jour
        int lastDay = paths[option.Underlyings[0]].GetLength(1) - 1;

        // Deltas individuels : un tableau par sous-jacent (delta_i)
        var deltaDict = option.Underlyings.ToDictionary(s => s, s => 0.0);
        // Boucle sur les sous-jacents
        foreach (var stock in option.Underlyings)
        {
            double[] deltas = new double[nbSimulations];
            // Boucle sur les simulations
            for (int p = 0; p < nbSimulations; p++)
            {
                // Prix final simule du sous-jacent
                double ST = paths[stock][p, lastDay];
                // Prix initial S0
                double S0 = stock.HistoricalPrices
                                .OrderBy(h => h.Key)
                                .Last().Value;
                // dPayoff/dST selon Call / Put
                double dPayoff_dST = DerivativePayoff(option, ST);
                // Pathwise derivative
                double dST_dS0 = ST / S0;
                // Delta pour cette simulation
                deltas[p] = dPayoff_dST * dST_dS0;
            }
            // Moyenne et actualisation
            deltaDict[stock] = Math.Exp(-option.Rate * option.TimeToMaturity) * deltas.Average();
        }
        return deltaDict;
    }

        private static double DerivativePayoff(Option option, double ST)
        // Methode static privee qui calcule la derivee du payoff par rapport au prix final S_T
        {
            return option switch
            {
                Call c => ST > c.Strike ? 1.0 : 0.0,
                Put  p => ST < p.Strike ? -1.0 : 0.0,
                _ => throw new NotSupportedException("Type d option non supporte pour le Delta Pathwise.")
            };
        }
    }
}