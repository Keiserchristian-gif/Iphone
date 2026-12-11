using FPVSim.Game;
using NUnit.Framework;

namespace FPVSim.Tests
{
    public class PhotoTourTests
    {
        static readonly string[] All = { "eck", "rheinufer", "schloss" };

        [Test]
        public void Select_WithoutAListTakesEveryView()
        {
            Assert.AreEqual(All, PhotoTour.Select(All, null, out string unknown));
            Assert.AreEqual("", unknown);
            Assert.AreEqual(All, PhotoTour.Select(All, "  ", out unknown));
        }

        [Test]
        public void Select_TakesTheNamedViewsOnceAndReportsUnknownOnes()
        {
            var take = PhotoTour.Select(All, "schloss, eck,schloss,gibtesnicht", out string unknown);
            Assert.AreEqual(new[] { "schloss", "eck" }, take);
            Assert.AreEqual("gibtesnicht", unknown);
        }

        [Test]
        public void FourK_IsUhd()
        {
            Assert.AreEqual(3840, PhotoTour.Width4K);
            Assert.AreEqual(2160, PhotoTour.Height4K);
        }
    }
}
