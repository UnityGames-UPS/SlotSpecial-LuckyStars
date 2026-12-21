using NUnit.Framework;

/// <summary>Checks SlotManager.PickWeighted, which picks the symbols shown on shuffled reels.</summary>
public class ShuffleWeightTests
{
    private static readonly float[] Weights = { 4f, 1f, 1f, 1f, 1f, 0f }; // the shipped default: gems ~half, +1 spin Star never

    [Test]
    public void ZeroWeight_IsNeverPicked_AndGemsTakeAboutHalf()
    {
        int gems = 0;
        const int steps = 1000;
        for (int i = 0; i <= steps; i++)
        {
            int id = SlotManager.PickWeighted(Weights, i / (float)steps);
            Assert.AreNotEqual(5, id, $"roll {i / (float)steps}");
            if (id == 0) gems++;
        }
        Assert.That(gems / (float)(steps + 1), Is.EqualTo(0.5f).Within(0.01f));
    }

    [Test]
    public void RollOfOne_PicksLastPositiveWeight()
    {
        Assert.AreEqual(4, SlotManager.PickWeighted(Weights, 1f));
    }
}
