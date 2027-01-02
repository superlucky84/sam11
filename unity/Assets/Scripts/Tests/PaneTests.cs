using NUnit.Framework;
using UnityEngine;

namespace Sam11.View.Tests
{
    public class PaneTests
    {
        private const string Key = "sam11.card";
        private string _before;

        [SetUp]
        public void 쓰던_자리를_챙겨_둔다() => _before = PlayerPrefs.GetString(Key, null);

        [TearDown]
        public void 쓰던_자리를_되돌린다()
        {
            if (string.IsNullOrEmpty(_before)) PlayerPrefs.DeleteKey(Key);
            else PlayerPrefs.SetString(Key, _before);
        }

        [Test]
        public void 옮긴_자리는_다시_켜도_그대로다([Values(true, false)] bool right, [Values(true, false)] bool bottom)
        {
            new Spot { Moved = true, Right = right, Bottom = bottom, X = 149, Y = 23 }.Save();
            Spot again = Spot.Load();
            Assert.IsTrue(again.Moved);
            Assert.AreEqual((right, bottom, 149f, 23f), (again.Right, again.Bottom, again.X, again.Y));
        }

        [Test]
        public void 옮긴_적이_없거나_적힌_것이_깨졌으면_정해진_자리에_뜬다([Values("", "left", "left top x 3", "1 2 3 4 5")] string kept)
        {
            PlayerPrefs.SetString(Key, kept);
            Assert.IsFalse(Spot.Load().Moved);
        }
    }
}
