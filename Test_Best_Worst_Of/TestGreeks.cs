using Microsoft.VisualStudio.TestTools.UnitTesting;
using Best_Worst_Of_Options;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;

namespace Test_Best_Worst_Of
{
    [TestClass]
    public class TestGreeks
    {   
        // Methode pour creer un stock avec une serie de prix historiques
        private Stock MakeStock(double[] prices)
        {
            var s = new Stock("X");
            for (int i = 0; i < prices.Length; i++)
                s.HistoricalPrices[new DateTime(2023, 1, 1).AddDays(i)] = prices[i];
            return s;
        }

        // 1. Verifie DerivativePayoff pour Call
        // - Si ST > K, doit retourner 1
        // - Si ST < K, doit retourner 0
        [TestMethod]
        public void DerivativePayoff_Call_ShouldBeCorrect()
        {
            // Création d une option Call Best-Of sur 1 sous jacent
            var option = new Call(
                new List<Stock> { MakeStock(new[] { 100.0 }) },
                strike: 100,
                pricingDate: DateTime.Now,
                maturityDate: DateTime.Now,
                payoffType: PayoffType.BestOf,
                rate: 0.0
            );

            // Récupérer méthode privée DerivativePayoff via réflexion
            var mi = typeof(Greeks).GetMethod(
                "DerivativePayoff",
                BindingFlags.NonPublic | BindingFlags.Static
            ) ?? throw new InvalidOperationException("Methode DerivativePayoff introuvable.");

            // Test ST > K -> Derive = 1
            var result1 = mi.Invoke(null, new object[] { option, 120.0 });
            // Si la valeur retournee est nulle, le test echoue
            Assert.IsNotNull(result1, "DerivativePayoff returned null.");
            // Conversion en double
            double val1 = Convert.ToDouble(result1);
            // Verification de la valeur
            Assert.AreEqual(1.0, val1);


            // Test ST < K -> Derive = 0
            var result2 = mi.Invoke(null, new object[] { option, 90.0 });
            // Si la valeur retournee est nulle, le test echoue
            Assert.IsNotNull(result2, "DerivativePayoff returned null.");
            // Conversion en double
            double val2 = Convert.ToDouble(result2);
            // Verification de la valeur
            Assert.AreEqual(0.0, val2);
        }

        // 2. Verifie DerivativePayoff pour Put
        // - Si ST < K, doit retourner -1
        // - Si ST > K, doit retourner 0
        [TestMethod]
        public void DerivativePayoff_Put_ShouldBeCorrect()
        {
            // Creation d une option Put Best-Of sur 1 sous jacent
            var option = new Put(
                new List<Stock> { MakeStock(new[] { 100.0 }) },
                strike: 100,
                pricingDate: DateTime.Now,
                maturityDate: DateTime.Now,
                payoffType: PayoffType.BestOf,
                rate: 0.0
            );
            // Recuperer methode privee DerivativePayoff via reflection
            var mi = typeof(Greeks).GetMethod(
                "DerivativePayoff",
                BindingFlags.NonPublic | BindingFlags.Static
            ) ?? throw new InvalidOperationException("Méthode DerivativePayoff introuvable.");

            // ST < K -> Derive = -1
            var r1 = mi.Invoke(null, new object[] { option, 80.0 });
            Assert.IsNotNull(r1);
            double v1 = Convert.ToDouble(r1);
            Assert.AreEqual(-1.0, v1);

            // ST > K -> Derive = 0
            var r2 = mi.Invoke(null, new object[] { option, 120.0 });
            Assert.IsNotNull(r2);
            double v2 = Convert.ToDouble(r2);
            Assert.AreEqual(0.0, v2);
        }

        // 3. Verifie DeltaVector
        // On ne peut pas tester une valeur exacte car cette fonction utilite MonteCarlo
        // On test le dictionnaire : 
        // - contient une entree par sous jacent
        // - valeur pas NaN
        // - pas d exception
        [TestMethod]
        public void DeltaVector_ShouldReturnFiniteValues()
        {
            // Creation d un stock
            var s = MakeStock(new[] { 100.0, 101.0, 102.0 });
            // Creation d une option Call Best-Of 
            // PricingDate telle qu on ait deux prix avant la date de pricing sinon erreur
            var option = new Call(
                new List<Stock> { s },
                strike: 100,
                pricingDate: new DateTime(2023,1,2),
                maturityDate: new DateTime(2023, 1, 5),
                payoffType: PayoffType.BestOf,
                rate: 0.01
            );
            // Calcul des deltas avec un petit nombre de simulations
            var deltas = Greeks.DeltaVector(option, nbSimulations: 20);
            // 1 sous jacent -> 1 delta
            Assert.AreEqual(1, deltas.Count);
            // valeur finie
            Assert.IsTrue(double.IsFinite(deltas[s]));
        }
    }
}
