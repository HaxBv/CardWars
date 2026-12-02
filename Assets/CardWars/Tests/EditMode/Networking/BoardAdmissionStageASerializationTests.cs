#if UNITY_EDITOR_WIN
using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;

public sealed class BoardAdmissionStageASerializationTests
{
    private static readonly string RecordId = new('a', 40);
    private static readonly string Proof = new('b', 64);

    [Test]
    public void Issue_ParsesModuleJsonTextIncludingExpiry()
    {
        var json = $"{{\"recordId\":\"{RecordId}\",\"proof\":\"{Proof}\",\"expiresAt\":1800000000}}";
        Assert.That(Parse("ParseIssued", json), Is.EqualTo((RecordId, Proof)));
    }

    [TestCase(false, "1800000000")]
    [TestCase(true, "\"1800000000\"")]
    public void Issue_RejectsWrongProofLengthOrExpiryType(bool validProof, string expiry)
    {
        var json = $"{{\"recordId\":\"{RecordId}\",\"proof\":\"{(validProof ? Proof : "bad")}\",\"expiresAt\":{expiry}}}";
        Assert.That(Assert.Throws<TargetInvocationException>(() => Parse("ParseIssued", json)).InnerException,
            Is.TypeOf<InvalidDataException>());
    }

    [TestCase(1)]
    [TestCase(2)]
    public void Redeem_ParsesVerifiedIdentityAndSeat(int seat) => Assert.That(
        Parse("ParseVerified", $"{{\"playerId\":\"synthetic\",\"seat\":{seat}}}"), Is.EqualTo(("synthetic", seat)));

    [TestCase("{\"playerId\":\"synthetic\",\"seat\":3}")]
    [TestCase("{\"playerId\":\"synthetic\",\"seat\":\"1\"}")]
    [TestCase("{\"seat\":1}")]
    public void Redeem_RejectsInvalidOrMissingFields(string json) => Assert.That(
        Assert.Throws<TargetInvocationException>(() => Parse("ParseVerified", json)).InnerException,
        Is.TypeOf<InvalidDataException>());

    // The test asmdef cannot reference the default Assembly-CSharp assembly directly.
    private static object Parse(string method, string json) =>
        Type.GetType("BoardAdmissionStageAWire, Assembly-CSharp", throwOnError: true)
            .GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { json });
}
#endif
