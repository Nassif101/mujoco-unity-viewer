using System;
using System.Collections.Generic;
using MujocoViewer.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace MujocoViewer.Core.Tests
{
    public sealed class FrameCodecTests
    {
        [Test]
        public void EncodesAsTheServerDoes()
        {
            var header = new JObject { ["t"] = 1.25, ["name"] = "fixture", ["list"] = new JArray(1, 2, 3) };
            var blocks = new List<float[]> { new[] { 1.5f, -2.0f }, Array.Empty<float>(), new[] { 3.25f } };
            var expected = Frames.Fixture("frame.bin");
            CollectionAssert.AreEqual(expected, FrameCodec.Encode(FrameType.State, header, blocks));

            Assert.IsTrue(FrameCodec.TryDecode(expected, out var frame, out var consumed));
            Assert.AreEqual(expected.Length, consumed);
            Assert.AreEqual(FrameType.State, frame.Type);
            Assert.AreEqual("fixture", (string)frame.Header["name"]);
            Assert.AreEqual(3, frame.Blocks.Length);
            CollectionAssert.AreEqual(new[] { 1.5f, -2.0f }, frame.Blocks[0]);
            Assert.AreEqual(0, frame.Blocks[1].Length);
            CollectionAssert.AreEqual(new[] { 3.25f }, frame.Blocks[2]);
        }

        [Test]
        public void PartialBufferIsIncomplete()
        {
            var bytes = Frames.Fixture("frame.bin");
            for (var n = 0; n < bytes.Length; ++n)
                Assert.IsFalse(FrameCodec.TryDecode(new ReadOnlySpan<byte>(bytes, 0, n), out _, out _), $"prefix {n}");
        }

        [Test]
        public void AnUnknownTypeStillDecodes()
        {
            var bytes = Frames.Fixture("frame.bin");
            BitConverter.GetBytes((ushort)99).CopyTo(bytes, 4);
            Assert.IsTrue(FrameCodec.TryDecode(bytes, out var frame, out var consumed), "for the viewer to skip");
            Assert.AreEqual(99, (int)frame.Type);
            Assert.AreEqual(bytes.Length, consumed);
        }

        [Test]
        public void OversizedOrInconsistentFramesAreMalformed()
        {
            var oversized = BitConverter.GetBytes((uint)(FrameCodec.MaxFrameBytes + 1));
            Assert.Throws<MalformedFrameException>(() => FrameCodec.TryDecode(oversized, out _, out _));

            var jsonPastEnd = Frames.Fixture("frame.bin");
            BitConverter.GetBytes(10_000u).CopyTo(jsonPastEnd, 6);  // json_len after [u32 length][u16 type]
            Assert.Throws<MalformedFrameException>(() => FrameCodec.TryDecode(jsonPastEnd, out _, out _));

            var badJson = FrameCodec.Encode(FrameType.Event, new JObject { ["event"] = "x" }, Array.Empty<float[]>());
            badJson[10] = (byte)'#';  // the JSON's first byte
            Assert.Throws<MalformedFrameException>(() => FrameCodec.TryDecode(badJson, out _, out _));
        }
    }
}
