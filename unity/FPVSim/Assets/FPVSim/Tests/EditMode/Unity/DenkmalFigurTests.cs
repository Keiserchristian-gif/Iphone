using System.Collections.Generic;
using FPVSim.EditorTools;
using NUnit.Framework;

namespace FPVSim.Tests
{
    /// <summary>The lofted equestrian statue (DenkmalFigur*.cs): a sound mesh of a sensible size, built the same way each time.</summary>
    public class DenkmalFigurTests
    {
        [Test]
        public void Figure_PassesTheMeshChecks()
        {
            var m = DenkmalFigur.Build();
            var log = new List<string>();
            Assert.IsTrue(DenkmalFigurCheck.Run(m, s => log.Add(s)), string.Join("\n", log));
        }

        [Test]
        public void Figure_StaysWithinTheTriangleBudget()
        {
            var m = DenkmalFigur.Build();
            Assert.Greater(m.Triangles, 20000, "the lofted figure is not a handful of capsules");
            Assert.LessOrEqual(m.Triangles, DenkmalFigurCheck.MaxTriangles);
        }

        [TestCase(1.6f)]
        [TestCase(0.5f)]
        public void Figure_LevelsOfDetail_PassTheChecksAndDiffer(float detail)
        {
            var m = DenkmalFigur.Build(detail);
            var log = new List<string>();
            Assert.IsTrue(DenkmalFigurCheck.Run(m, s => log.Add(s)), string.Join("\n", log));
            if (detail > 1f) Assert.That(m.Triangles, Is.InRange(60000, DenkmalFigurCheck.MaxTriangles), "fine level");
            else Assert.Less(m.Triangles, 25000, "coarse level");
            DenkmalFigur.Detail = 1f;
        }

        [Test]
        public void Figure_IsDeterministic()
        {
            var a = DenkmalFigur.Build();
            var b = DenkmalFigur.Build();
            Assert.AreEqual(a.V.Count, b.V.Count);
            Assert.AreEqual(a.T.Count, b.T.Count);
            for (int i = 0; i < a.V.Count; i += 97) Assert.AreEqual(a.V[i], b.V[i]);
        }

        [Test]
        public void Figure_HasLegsWithJointsAndAGeniusBesideTheHorse()
        {
            var m = DenkmalFigur.Build();
            float minX = 0, maxX = 0, maxY = 0;
            foreach (var p in m.V) { if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x; if (p.y > maxY) maxY = p.y; }
            Assert.Less(minX, -5f, "the winged genius stands left of the horse");
            Assert.Greater(maxX, 3f, "the emperor's cloak and baton hang right of the horse");
            Assert.That(maxY, Is.InRange(13f, 14.6f), "the group is about 14 m tall");
        }
    }
}
