using System;
using NUnit.Framework;

namespace Hlight.Debug.Hub.Tests
{
    public class DebugHubIconTests
    {
        [Test]
        public void EverySymbol_HasSomethingToDraw_InsideItsBox()
        {
            foreach (DebugHubIcon.Symbol symbol in Enum.GetValues(typeof(DebugHubIcon.Symbol)))
            {
                var parts = DebugHubIcon.Parts(symbol);
                Assert.IsNotEmpty(parts, symbol.ToString());
                foreach (var part in parts)
                {
                    Assert.GreaterOrEqual(part.Points.Length, 2, symbol.ToString());
                    foreach (var point in part.Points)
                        Assert.IsTrue(Math.Abs(point.x) <= 0.5f && Math.Abs(point.y) <= 0.5f, $"{symbol} {point}");
                }
            }
        }

        [Test]
        public void StarFilled_IsFilled_StarIsAnOutline()
        {
            Assert.IsTrue(DebugHubIcon.Parts(DebugHubIcon.Symbol.StarFilled).Exists(part => part.Filled));
            Assert.IsFalse(DebugHubIcon.Parts(DebugHubIcon.Symbol.Star).Exists(part => part.Filled));
        }
    }
}
