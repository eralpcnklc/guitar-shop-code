using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using GuitarShop.Logic;

public class NewTestScript
{
    // A Test behaves as an ordinary method
    [Test]
    public void WillBuy_PriceBelowLimit_ReturnsTrue()
    {
        bool result = PriceRules.WillBuy(1100,1000,0.15f);
        Assert.IsTrue(result);
    }
}

