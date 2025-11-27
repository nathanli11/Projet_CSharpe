using System;
using System.Collections.Generic;
using System.Linq;
using Plotly.NET;
using Plotly.NET.TraceObjects;
using Plotly.NET.LayoutObjects;

namespace Best_Worst_Of_Options
{
    public static class MonteCarlo
    // Classe static MonteCarlo pour la simulation de trajectoires de prix d'actifs sous-jacents
    {
        // 1. Gaussian generator (Box-Muller)
        private static double NormalSample(Random rng)
        {
            // Transformee de Box-Muller pour generer une va normale centre reduite
            double u1 = 1.0 - rng.NextDouble();
            double u2 = 1.0 - rng.NextDouble();
            // u1 et u2 sont uniformes dans (0,1)
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }
        // 2. Matrice de covariance (daily)
        private static double[,] ComputeCovarianceMatrix(List<double[]> returnsList)
        // Chaque element de returnsList est un tableau de rendements log quotidiens d'un actif
        // Si une series a moins de 2 rendements, covariance nulle
        {
            // Nombre d'actifs
            int n = returnsList.Count;
            double[,] cov = new double[n, n];
            // Moyennes de chaque serie
            double[] means = returnsList.Select(r => r.Average()).ToArray();

            // Calcul de la covariance
            for (int i = 0; i < n; i++)
            {
                for (int j = i; j < n; j++)
                {
                    double[] Ri = returnsList[i];
                    double[] Rj = returnsList[j];
                    // Longueur minimale pour la covariance
                    int len = Math.Min(Ri.Length, Rj.Length);

                    // Series trop courtes (2 rendements)
                    if (len < 2)
                    {
                        cov[i, j] = 0.0;
                        cov[j, i] = 0.0;
                        continue;
                    }
                    // Initialisation de sum
                    double sum = 0.0;
                    // Calcul de la covariance empirique
                    for (int k = 0; k < len; k++)
                        sum += (Ri[k] - means[i]) * (Rj[k] - means[j]);
                    // Covariance
                    double covij = sum / (len - 1);
                    // Symetrie
                    cov[i, j] = covij;
                    cov[j, i] = covij;
                }
            }
            return cov;
        }

        // 3. Matrice de correlation (normalisation)
        private static double[,] CovarianceToCorrelation(double[,] cov)
        {
            // Nombre d actifs
            int n = cov.GetLength(0);
            double[,] corr = new double[n, n];

            double[] std = new double[n];
            // Calcul des ecarts-types
            for (int i = 0; i < n; i++)
                std[i] = Math.Sqrt(cov[i, i]);
            // Normalisation
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    if (std[i] == 0 || std[j] == 0)
                    {
                        // Cas volatilité nulle
                        corr[i, j] = (i == j ? 1.0 : 0.0);
                        continue;
                    }
                    
                    double raw = cov[i, j] / (std[i] * std[j]);
                    // Clamp pour forcer la valeur dans [-1, 1] 
                    corr[i, j] = Math.Clamp(raw, -1.0, 1.0);
                }
            }
            return corr;
        }

        // 4. Robust Cholesky decomposition
        private static double[,] Cholesky(double[,] A)
        // Decomposition de Cholesky A = L*L'
        // Cela stabilite le montecarlo multi actif
        {
            int n = A.GetLength(0);
            double[,] L = new double[n, n];

            // stabilisation 
            double eps = 1e-10;

            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j <= i; j++)
                {
                    double sum = 0.0;
                    // Somme des produits
                    for (int k = 0; k < j; k++)
                        sum += L[i, k] * L[j, k];

                    if (i == j)
                    {
                        // Diagonale
                        double v = A[i, i] - sum;
                        if (v <= 0) v = eps;     // Correction si matrice quasi-singulière
                        L[i, j] = Math.Sqrt(v);
                    }
                    else
                    {
                        // Hors diagonale
                        L[i, j] = (A[i, j] - sum) / L[j, j];
                    }
                }
            }
            return L;
        }

        // 5. Simualtion Monte Carlo multi-actifs
        // Simule des chemins multi-actifs correles
        // Output : paths[Stock] = matrice [numPaths * numDays]
        public static Dictionary<Stock, double[,]> MonteCarloSimulations(
            List<Stock> Underlyings,
            DateTime PricingDate,
            DateTime MaturityDate,
            int numPaths,
            double riskFreeRate)
        {
            int n = Underlyings.Count;
            int totalDays = (MaturityDate - PricingDate).Days;

            // Structure de sortie
            var Paths = new Dictionary<Stock, double[,]>();
            foreach (var s in Underlyings)
                Paths[s] = new double[numPaths, totalDays + 1];

            // 1. Extraction des log rendements historiques (avant la pricingDate)
            List<double[]> returnsList = new List<double[]>();
            double[] S0 = new double[n];

            for (int i = 0; i < n; i++)
            {
                var udl = Underlyings[i];

                // Donnees historiques disponible avant la pricingDate
                var sorted = udl.HistoricalPrices
                                .Where(h => h.Key <= PricingDate)
                                .OrderBy(h => h.Key)
                                .ToList();
                // Verification de la disponibilite des donnees
                if (sorted.Count < 2)
                    throw new Exception($"Pas assez de données avant {PricingDate:yyyy-MM-dd} pour {udl.Ticker}");

                // Spot = dernier prix connu
                S0[i] = sorted.Last().Value;

                double[] prices = sorted.Select(h => h.Value).ToArray();

                // log rendements
                double[] rdt = new double[prices.Length - 1];
                for (int k = 1; k < prices.Length; k++)
                    rdt[k - 1] = Math.Log(prices[k] / prices[k - 1]);

                returnsList.Add(rdt);
            }

            // 2. Covariance / correlation / Cholesky
            double[,] cov = ComputeCovarianceMatrix(returnsList);
            double[,] corr = CovarianceToCorrelation(cov);
            double[,] chol = Cholesky(corr);

            // Volatilites journalieres
            double[] sigmaDaily = new double[n];
            for (int i = 0; i < n; i++)
                sigmaDaily[i] = Math.Sqrt(cov[i, i]);

            // 3. Parametres de simulation
            // pas de temps journalier
            double dt = 1.0 / 252.0;
            // racine de dt
            double sqrtDt = Math.Sqrt(dt);

            // drift quotidienne
            double[] driftDaily = new double[n];
            // Calcul du drift
            for (int i = 0; i < n; i++)
                driftDaily[i] = (riskFreeRate - 0.5 * sigmaDaily[i] * sigmaDaily[i]) * dt;
            // Generateur de nombres aleatoires
            Random rng = new Random();

            // 4. Monte Carlo simulation
            for (int p = 0; p < numPaths; p++)
            {
                double[] spot = (double[])S0.Clone();

                //  S(0)
                for (int i = 0; i < n; i++)
                    Paths[Underlyings[i]][p, 0] = spot[i];

                // Pour chaque jour entre PricingDate et MaturityDate
                for (int day = 1; day <= totalDays; day++)
                {
                    // Normales independantes
                    double[] Z = new double[n];
                    for (int i = 0; i < n; i++)
                        Z[i] = NormalSample(rng);

                    // Normales correlees
                    double[] Y = new double[n];
                    for (int i = 0; i < n; i++)
                    {
                        double sum = 0.0;
                        for (int j = 0; j < n; j++)
                            sum += chol[i, j] * Z[j];
                        Y[i] = sum;
                    }
                    // Mise a jour des prix
                    for (int i = 0; i < n; i++)
                    {
                        spot[i] *= Math.Exp(driftDaily[i] + sigmaDaily[i] * sqrtDt * Y[i]);
                        Paths[Underlyings[i]][p, day] = spot[i];
                    }
                }
            }
            return Paths;
        }

        // 6. Export des trajectoires pour visualisation 3D
        public static void ExportAllPathsFor3D(
            Dictionary<Stock, double[,]> paths,
            DateTime pricingDate,
            string filePath)
        {
            using (var w = new StreamWriter(filePath))
            {
                w.WriteLine("PathIndex,Date,Price,TickerIndex,Ticker");

                var tickers = paths.Keys.Select(s => s.Ticker).ToList();
                var tickerIndex = tickers
                    .Select((t, i) => new { Ticker = t, Index = i })
                    .ToDictionary(x => x.Ticker, x => x.Index);

                // Boucle sur chaque sous jacent
                foreach (var kvp in paths)
                {
                    Stock stock = kvp.Key;
                    double[,] matrix = kvp.Value;

                    int numPaths = matrix.GetLength(0);
                    int numSteps = matrix.GetLength(1);
                    int z = tickerIndex[stock.Ticker];

                    for (int p = 0; p < numPaths; p++)
                    {
                        for (int t = 0; t < numSteps; t++)
                        {
                            DateTime date = pricingDate.AddDays(t);
                            double price = matrix[p, t];

                            w.WriteLine(
                                $"{p}," +
                                $"{date:yyyy-MM-dd}," +
                                $"{price.ToString(System.Globalization.CultureInfo.InvariantCulture)}," +
                                $"{z}," +
                                $"{stock.Ticker}"
                            );
                        }
                    }
                }
            }

            Console.WriteLine($"[MonteCarlo] Export {filePath} avec toutes les simulations pour analyse 3D.");
        }
    }
}