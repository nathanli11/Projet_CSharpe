using Microsoft.VisualStudio.TestTools.UnitTesting;
using Best_Worst_Of_Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Test_Best_Worst_Of
{
    [TestClass]
    public class TestMonteCarlo
    {
        // Methode pour acceder a une methode privee
        private T InvokePrivate<T>(string methodName, params object[] args)
        {
            var mi = typeof(MonteCarlo).GetMethod(
                methodName,
                BindingFlags.NonPublic | BindingFlags.Static
            ) ?? throw new InvalidOperationException($"Méthode {methodName} introuvable dans MonteCarlo.");

            object? result = mi.Invoke(null, args);
            if (result is T typed)
                return typed;

            throw new InvalidCastException($"Impossible de caster le résultat de {methodName} en {typeof(T)}");
        }


        // 1) TEST NormalSample()
        // Test des proprietes statistiques et pas la distribution complete
        // - moyenne proche de 0
        // - variance proche de 1
        [TestMethod]
        public void NormalSample_ShouldHaveMean0_AndVariance1()
        {
            // Génération d un grand nombre d échantillons avec un seed fixe
            var rng = new Random(42);
            var samples = new double[50000];
            // Remplissage du tableau avec la methode utilitaire
            for (int i = 0; i < samples.Length; i++)
                samples[i] = InvokePrivate<double>("NormalSample", rng);
            // Calcul de la moyenne et de la variance
            double mean = samples.Average();
            double variance = samples.Select(x => x * x).Average() - mean * mean;
            // Verifs
            Assert.IsTrue(Math.Abs(mean) < 0.03, $"Mean too far from 0: {mean}");
            Assert.IsTrue(Math.Abs(variance - 1.0) < 0.05, $"Variance too far from 1: {variance}");
        }


        // 2) TEST ComputeCovarianceMatrix()
        // Construction d une matrice de covariance a partir de 2 series
        // Verification :
        // - symetrie (cov[i,j] == cov[j,i])
        // - variance positive (cov[i,i] > 0)
        [TestMethod]
        public void CovarianceMatrix_ShouldBeSymmetric_AndPositiveVariance()
        {
            // Creation de 2 series de rendements
            var returnsList = new List<double[]>
            {
                new double[]{ 0.01, -0.02, 0.015, -0.005 },
                new double[]{ 0.03, -0.01, 0.02,  0.00 }
            };
            // Calcul de la matrice de covariance via la methode privee
            var cov = InvokePrivate<double[,]>("ComputeCovarianceMatrix", returnsList);
            // Verifs
            // Symetrie
            Assert.AreEqual(cov[0, 1], cov[1, 0]);
            // Variances
            Assert.IsTrue(cov[0, 0] > 0);
            Assert.IsTrue(cov[1, 1] > 0);
        }


        // 3) TEST CovarianceToCorrelation()
        // Verification des proprietes d une matrice de correlation
        // - diagonale = 1
        // - elements hors diagonale entre -1 et 1
        // - symetrie
        [TestMethod]
        public void CorrelationMatrix_ShouldBeValid()
        {
            // Creation d une matrice de covariance
            double[,] cov =
            {
                { 0.04, 0.02 },
                { 0.02, 0.09 }
            };
            // Conversion en matrice de correlation
            var corr = InvokePrivate<double[,]>("CovarianceToCorrelation", cov);
            // Verifs
            // Diagonale = 1
            Assert.AreEqual(1.0, corr[0, 0], 1e-10);
            Assert.AreEqual(1.0, corr[1, 1], 1e-10);
            // Elements hors diagonale entre -1 et 1
            Assert.IsTrue(corr[0, 1] <= 1 && corr[0, 1] >= -1);
            // Symetrie
            Assert.AreEqual(corr[0, 1], corr[1, 0]);
        }


        // 4) TEST Cholesky()
        // Verification de L*L' = A
        [TestMethod]
        public void Cholesky_ShouldRebuildOriginalMatrix()
        {
            // Matrice de correlation 2x2
            double[,] A =
            {
                { 1.0, 0.6 },
                { 0.6, 1.0 }
            };
            // Calcul de la decomposition de Cholesky
            var L = InvokePrivate<double[,]>("Cholesky", A);
            // Reconstruction de A via L*L'
            double[,] R = new double[2, 2];
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                    for (int k = 0; k < 2; k++)
                        R[i, j] += L[i, k] * L[j, k];
            // Verifs
            // Comparaison element par element
            Assert.AreEqual(A[0, 0], R[0, 0], 1e-6);
            Assert.AreEqual(A[1, 1], R[1, 1], 1e-6);
            Assert.AreEqual(A[0, 1], R[0, 1], 1e-5);
        }


        // 5) TEST MonteCarloSimulations()
        // Creation d un stock minimal avec 3 prix historiques
        // Verification:
        // - matrice de bonnes dimensions
        // - pas de prix negatifs
        [TestMethod]
        public void MonteCarloSimulations_ShouldReturnPositivePrices()
        {
            // Stock 
            var s = new Stock("TEST");
            s.HistoricalPrices[new DateTime(2023,1,1)] = 100;
            s.HistoricalPrices[new DateTime(2023,1,2)] = 101;
            s.HistoricalPrices[new DateTime(2023,1,3)] = 102;
            // Liste des sous jacents
            var underlyings = new List<Stock>{ s };
            // Lancement des simulations
            var paths = MonteCarlo.MonteCarloSimulations(
                underlyings,
                new DateTime(2023,1,3),
                new DateTime(2023,1,10),
                50, // 50 simulations
                0.02 // 2% taux sans risque
            );
            // Recuperation de la matrice de prix simules
            var matrix = paths[s];
            // Verifs
            // Dimensions 50 simulations
            Assert.AreEqual(50, matrix.GetLength(0));
            // 8 jours simules
            Assert.AreEqual(8, matrix.GetLength(1));
            // Pas de prix negatifs
            foreach (var x in matrix)
                Assert.IsTrue(x > 0);
        }
        // 6) TEST MonteCarloSimulations()
        // Verification qu il n y a pas de NaN dans les resultats
        [TestMethod]
        public void MonteCarloSimulations_ShouldNotContainNaN()
        {
            // Stock
            var s = new Stock("TEST2");
            s.HistoricalPrices[new DateTime(2023,1,1)] = 100;
            s.HistoricalPrices[new DateTime(2023,1,2)] = 102;
            
            var underlyings = new List<Stock>{ s };

            var paths = MonteCarlo.MonteCarloSimulations(
                underlyings,
                new DateTime(2023,1,2),
                new DateTime(2023,1,5),
                20,
                0.01
            );

            var matrix = paths[s];
            // Verif pas de NaN
            foreach (var x in matrix)
                Assert.IsFalse(double.IsNaN(x));
        }
    }
}
