using Microsoft.VisualStudio.TestTools.UnitTesting;
using Best_Worst_Of_Options;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace Test_Best_Worst_Of
{
    [TestClass]
    public class TestPortfolioReplication
    {
        // Methode utilitaire pour creer un stock avec une serie de prix
        private Stock MakeStock(double[] prices)
        {
            var s = new Stock("S");
            for (int i = 0; i < prices.Length; i++)
                s.HistoricalPrices[new DateTime(2023,1,1).AddDays(i)] = prices[i];
            return s;
        }
        // Methode utilitaire pour creer une option Call Best-Of sur un stock
        private Call MakeCall(Stock s)
        {
            return new Call(
                new List<Stock>{s},
                strike: 100,
                pricingDate: new DateTime(2023,1,1),
                maturityDate: new DateTime(2023,1,5),
                payoffType: PayoffType.BestOf,
                rate: 0.01
            );
        }
        // Methode utilitaire pour definir la valeur de Cash via Reflection
        private void SetCash(PortfolioReplication pr, double amount)
        {
            var cashProp = typeof(PortfolioReplication)
                .GetProperty("Cash", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);

            cashProp!.SetValue(pr, amount);
        }

        // 1. AccrueCash doit augmenter le cash
        // On doit appeler AccrueCash deux fois pour simuler la croissance
        [TestMethod]
        public void AccrueCash_ShouldGrowCash()
        {
            // Stock avec deux prix
            var s = MakeStock(new[]{100.0,101.0});
            var option = MakeCall(s);
            // PortfolioReplication
            var pr = new PortfolioReplication(option);
            // Initialisation du cash a 100 via Reflection
            SetCash(pr, 100.0);

            // AccrueCash(date) via Reflection car méthode private
            var method = typeof(PortfolioReplication)
                .GetMethod("AccrueCash", BindingFlags.NonPublic | BindingFlags.Instance);

            // 1er appel : initialise _lastUpdateDate (ne doit pas appliquer d interet)
            method!.Invoke(pr, new object[]{ new DateTime(2023,1,1) });

            // 2e appel : croissance réelle
            method!.Invoke(pr, new object[]{ new DateTime(2023,1,2) });
            
            // Verif : cash doit avoir augmente via exp(rate*dt)
            Assert.IsTrue(pr.Cash > 100);

        }

        // 2. GetPortfolioValue doit calculer correctement la valeur
        // Valeur = cash + sum(positions * prix du jour)
        [TestMethod]
        public void GetPortfolioValue_ShouldComputeCorrectly()
        {
            // Stock avec deux prix
            var s = MakeStock(new[]{100.0,120.0});
            var option = MakeCall(s);

            var pr = new PortfolioReplication(option);

            SetCash(pr, 50); // cash initial de 50
            pr.CurrentPositions[s] = 2; // 2 actions

            // Valeur attendue = 50 + 2*120 = 290
            double value = pr.GetPortfolioValue(new DateTime(2023,1,2));
            Assert.AreEqual(290, value);
        }

        // 3. GetPortfolioState doit retourner un dictionnaire avec les cles attendues
        [TestMethod]
        public void GetPortfolioState_ShouldContainExpectedKeys()
        {
            // Stock avec deux prix
            var s = MakeStock(new[]{100.0,110.0});
            var option = MakeCall(s);

            var pr = new PortfolioReplication(option);
            SetCash(pr, 10); // cash initial de 10
            pr.CurrentPositions[s] = 1; // 1 action
            // On appelle la methode avec un petit nombre de simulations
            var state = pr.GetPortfolioState(new DateTime(2023,1,2), nbSimulations: 3);
            // Verif des cles
            Assert.IsTrue(state.ContainsKey("cash"));
            Assert.IsTrue(state.ContainsKey("value"));
            Assert.IsTrue(state.ContainsKey("S_spot"));
            Assert.IsTrue(state.ContainsKey("S_qty"));
            Assert.IsTrue(state.ContainsKey("S_delta"));
        }
    }
}
