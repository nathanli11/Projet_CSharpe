using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Best_Worst_Of_Options
{
    public class BackTests
    // Cette classe permet d executer un backtest complet d une option et de realiser un PnL Neutrality Test
    // S'appuie sur Monte Carlo ; PortofolioReplication; Market
    // L objectif est de verifier que le model est PnL neutral
    {
        private readonly Market market;

        public BackTests(Market market)
        {
            this.market = market;
        }

        // 1) Backtest d une option individuelle
        public double RunSingleHedgingPnL(Option option, int nbSimulations)
        {
            // Creation d un portfeuille pour repliquer l option
            var replication = new PortfolioReplication(option, notional: 1.0);
            // Utilisation du premier sous jacent pour obtenir info
            var stock = market[option.Underlyings[0].Ticker];
            // Date de hedging
            var hedgeDates = stock.HistoricalPrices.Keys
                .Where(d => d >= option.PricingDate && d <= option.MaturityDate)
                .OrderBy(d => d)
                .ToList();

            if (hedgeDates.Count < 2)
                return double.NaN;

            // Initialisation du portefeuille delta-hedge
            replication.InitializeHedgedPortfolio(hedgeDates.First(), nbSimulations);

            // Hedging quotidien -> rebalancement successif
            foreach (var date in hedgeDates.Skip(1))
                replication.Rebalance(date, nbSimulations);

            // Valeur du portefeuille a maturite
            double portfolioFinal = replication.GetPortfolioValue(option.MaturityDate);

            // Payoff 
            double payoffRealise = option.PayoffAtMaturity();

            // PnL du hedging
            return portfolioFinal - payoffRealise;
        }

        // 2) PnL Neutrality Test 
        // Genere des options aleatoires (Random BestOf / WorstOf + Call / Put, strike aleatoire...)
        // L objectif est de verifier statistiquement que le modele est coherent

        public List<double> RunPnLNeutralityTest(
            int numberOfOptions,
            int nbSimulations,
            double strikeLower = 0.8,
            double strikeUpper = 1.2,
            string csvPath = "PnLNeutrality.csv"
        )
        {
            Console.WriteLine("TEST DE NEUTRALITE DU PnL SUR OPTIONS RANDOM");

            Random random = new Random();
            List<double> pnls = new();

            // Listes des sous-jacents et dates
            var tickers = market.Stocks.Keys.ToList();
            // On utilise le premier stock comme reference pour les dates
            var referenceStock = market[tickers[0]];
            var allDates = referenceStock.HistoricalPrices.Keys.OrderBy(d => d).ToList();
            int N = allDates.Count;


            // CSV initialisation
            bool writeHeader = !File.Exists(csvPath);
            using StreamWriter writer = new(csvPath, append: true);

            if (writeHeader)
            {
                writer.WriteLine(
                    "Index,PricingDate,MaturityDate,MaturityDays,Strike,Type,PayoffType,OptionPrice,PnL," +
                    string.Join(",", tickers.Select(t => $"{t}_spot"))
                );
            }

            // Boucle de generation d option aleatoire
            for (int i = 0; i < numberOfOptions; i++)
            {
                int minLookback = 20; // jours minimum pour la covariance MC
                int idx = random.Next(minLookback, N - 1);

                DateTime pricingDate = allDates[idx];

                DateTime maturityDate = pricingDate.AddDays(30); // maturite courte pour backtest


                // Spots initiaux
                double[] spots = tickers.Select(t => market[t].HistoricalPrices[pricingDate]).ToArray();
                double avgSpot = spots.Average();


                // Strike aleatoire
                double strike = avgSpot * (strikeLower + random.NextDouble() * (strikeUpper - strikeLower));
                // Sous-jacents de l option
                var underlyings = tickers.Select(t => market[t]).ToList();
                double rate = 0.00;

                // A) Tirage aleatoire BestOf / WorstOf
                PayoffType payoffType =
                    random.NextDouble() < 0.5 ? PayoffType.BestOf : PayoffType.WorstOf;

                // B) Tirage aleatoire Call / Put
                bool isCall = random.NextDouble() < 0.5;

                // Creation de l option
                Option option;
                if (isCall)
                {
                    option = new Call(
                        underlyings,
                        strike,
                        pricingDate,
                        maturityDate,
                        payoffType,
                        rate
                    );
                }
                else
                {
                    option = new Put(
                        underlyings,
                        strike,
                        pricingDate,
                        maturityDate,
                        payoffType,
                        rate
                    );
                }

                // Prix theorique de l option (MC)
                option.PricingDate = pricingDate;
                double optionPrice = option.Price(nbSimulations);

                // PnL du hedging
                double pnl = RunSingleHedgingPnL(option, nbSimulations);
                pnls.Add(pnl);

                // Ecriture CSV
                var row = new List<string>
                {
                    i.ToString(),
                    pricingDate.ToString("yyyy-MM-dd"),
                    maturityDate.ToString("yyyy-MM-dd"),
                    strike.ToString(CultureInfo.InvariantCulture),
                    isCall ? "Call" : "Put",
                    payoffType.ToString(),
                    optionPrice.ToString(CultureInfo.InvariantCulture),
                    pnl.ToString(CultureInfo.InvariantCulture)
                };
                //CultureInfo.InvariantCulture pour format numerique standard

                row.AddRange(spots.Select(s => s.ToString(CultureInfo.InvariantCulture)));

                writer.WriteLine(string.Join(",", row));
            }

            // Statistiques globales
            double mean = pnls.Average();
            double variance = pnls.Select(p => (p - mean) * (p - mean)).Average();
            double std = Math.Sqrt(variance);
            double stderr = std / Math.Sqrt(numberOfOptions);
            // Affichage resultats
            Console.WriteLine();
            Console.WriteLine("=============== RÉSULTATS GLOBAUX ==================");
            Console.WriteLine($"Nombre d'options testées : {numberOfOptions}");
            Console.WriteLine($"Moyenne PnL              : {mean:F6}");
            Console.WriteLine($"Écart-type               : {std:F6}");
            Console.WriteLine($"Erreur standard          : {stderr:F6}");
            Console.WriteLine($"CSV exporté              : {Path.GetFullPath(csvPath)}");
            Console.WriteLine("=====================================================");

            return pnls;
        }
    }
}
