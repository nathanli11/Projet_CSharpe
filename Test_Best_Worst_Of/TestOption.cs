using Microsoft.VisualStudio.TestTools.UnitTesting;
using Best_Worst_Of_Options;
using System;
using System.Collections.Generic;

namespace Test_Best_Worst_Of
{
    [TestClass]
    public class TestOption
    {
        // Creation d un stock avec un prix unique
        private Stock MakeStock(string name, double price)
        {
            var s = new Stock(name);
            s.HistoricalPrices[new DateTime(2023,1,1)] = price;
            return s;
        }

        // 1. Payoff Call sur un seul sous jacent
        // Pour un call payoff = max(S-K, 0)
        [TestMethod]
        public void CallPayoff_ShouldBeCorrect()
        {
            // Stock a 100
            var s = MakeStock("A", 100);
            // Call Best-Of strike 100
            var call = new Call(
                new List<Stock>{ s },
                strike: 100,
                pricingDate: DateTime.Now,
                maturityDate: DateTime.Now,
                payoffType: PayoffType.BestOf,
                rate: 0
            );
            // Tests : deux scenarions de prix haut et bas
            var pricesHigh = new Dictionary<Stock,double>{{s,120}};
            var pricesLow  = new Dictionary<Stock,double>{{s, 80}};
            // Verifs
            // 120-100 = 20
            Assert.AreEqual(20, call.Payoff(pricesHigh));
            // max(80-100,0) = 0
            Assert.AreEqual(0,  call.Payoff(pricesLow));
        }

        // 2. Payoff Put sur un seul sous jacent
        // Pour un put payoff = max(K-S, 0)
        [TestMethod]
        public void PutPayoff_ShouldBeCorrect()
        {   // Stock a 100
            var s = MakeStock("A", 100);
            // Put Best-Of strike 100
            var put = new Put(
                new List<Stock>{ s },
                strike: 100,
                pricingDate: DateTime.Now,
                maturityDate: DateTime.Now,
                payoffType: PayoffType.BestOf,
                rate: 0
            );
            // Tests : deux scenarions de prix haut et bas
            var pricesLow  = new Dictionary<Stock,double>{{s, 80}};
            var pricesHigh = new Dictionary<Stock,double>{{s,120}};
            // Verifs
            // 100-80 = 20
            Assert.AreEqual(20, put.Payoff(pricesLow));
            // max(100-120,0) = 0
            Assert.AreEqual(0,  put.Payoff(pricesHigh));
        }

        // 3. Payoff BestOf(CALL)
        // Best of : payoff base sur le sous jacent qui performe le mieux
        [TestMethod]
        public void Payoff_BestOf_ShouldSelectHighest()
        {
            // Trois stocks avec des prix differents
            var A = MakeStock("A", 100);
            var B = MakeStock("B", 120);
            var C = MakeStock("C", 110);
            // Call Best-Of sur les trois
            var call = new Call(
                new List<Stock>{A,B,C},
                strike: 100,
                pricingDate: DateTime.Now,
                maturityDate: DateTime.Now,
                payoffType: PayoffType.BestOf,
                rate: 0
            );
            // Verif : doit selectionner le plus haut (B=120)
            var prices = new Dictionary<Stock,double>{{A,100},{B,120},{C,110}};
            // Payoff = 120 - 100 = 20
            Assert.AreEqual(20, call.Payoff(prices));
        }

        // 4. Payoff WorstOf(PUT)
        // Worst of : payoff base sur le sous jacent qui performe le moins bien
        [TestMethod]
        public void Payoff_WorstOf_ShouldSelectLowest()
        {
            // Trois stocks avec des prix differents
            var A = MakeStock("A", 80);
            var B = MakeStock("B",100);
            var C = MakeStock("C",120);
            // Put Worst-Of sur les trois
            var put = new Put(
                new List<Stock>{A,B,C},
                strike: 100,
                pricingDate: DateTime.Now,
                maturityDate: DateTime.Now,
                payoffType: PayoffType.WorstOf,
                rate: 0
            );
            // Verif : doit selectionner le plus bas (A=80)
            var prices = new Dictionary<Stock,double>{{A,80},{B,100},{C,120}};
            // Payoff = 100 - 80 = 20
            Assert.AreEqual(20, put.Payoff(prices));
        }

        // 5. PayoffAtMaturity doit utiliser les prix historiques
        // Exemple : A[2023-01-02] = 120, strike = 100, Call ->20
        [TestMethod]
        public void PayoffAtMaturity_ShouldUseHistoricalPrices()
        {
            // Stock avec prix historique
            var A = new Stock("A");
            A.HistoricalPrices[new DateTime(2023,1,1)] = 100;
            A.HistoricalPrices[new DateTime(2023,1,2)] = 120;
            // Call Best-Of sur A
            var call = new Call(
                new List<Stock>{A},
                strike: 100,
                pricingDate: new DateTime(2023,1,1),
                maturityDate: new DateTime(2023,1,2),
                payoffType: PayoffType.BestOf,
                rate: 0
            );
            // Verif : PayoffAtMaturity doit retourner 20
            Assert.AreEqual(20, call.PayoffAtMaturity());
        }
    }
}
