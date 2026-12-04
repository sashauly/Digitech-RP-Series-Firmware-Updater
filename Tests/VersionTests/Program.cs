using System.Globalization;
using NetUpdaterClone.Core;

var failures = new List<string>();
var checks = 0;

void Check(string name, bool passed)
{
    checks++;
    if (!passed)
        failures.Add(name);
}

// Replay the configuration reply captured from a stock RP255 running 1.1.
// Exercise the real Super7 decoder and the same version parser used by QueryVersion.
var capturedFrame = Convert.FromHexString("F0000010005E0809000110000001010000005EF7");
var message = SysexCodec.Decode(capturedFrame);
Check("Captured reply is RP255 configuration", message.Cmd == 0x09 &&
    message.FamilyId == 0x5E && message.ProductId == 0x08);
var capturedVersion = MidiTargetDevice.DecodeVersion(message);
Check($"RP255 01 10: expected 1.1, got {capturedVersion}", capturedVersion == "1.1");
Check("Version parser consumes only the two firmware bytes", message.Pos == 2);
Check("Installed RP255 1.1 matches catalogue 1.1",
    VersionComparer.Compare("1.1", capturedVersion) == 0);
Check("A newer revision remains visible in the newer-only filter",
    VersionComparer.IsNewer("1.2", capturedVersion));
Check("The installed revision is excluded from the newer-only filter",
    !VersionComparer.IsNewer("1.1", capturedVersion));
Check("An older revision is excluded from the newer-only filter",
    !VersionComparer.IsNewer("1.0", capturedVersion));

var versions = new (byte Major, byte Minor, string Expected)[]
{
    (0x01, 0x00, "1.0"),
    (0x01, 0x01, "1.01"),
    (0x01, 0x03, "1.03"),
    (0x01, 0x10, "1.1"),
    (0x01, 0x20, "1.2"),
    (0x01, 0x99, "1.99"),
    (0x02, 0x00, "2.0"),
    (0x09, 0x99, "9.99"),
    // Preserve the alternate packed-major/minor and hexadecimal-major formats.
    (0x00, 0x00, "0.0"),
    (0x00, 0x12, "1.2"),
    (0x00, 0x20, "2.0"),
    (0x00, 0x99, "9.9"),
    (0x0A, 0x12, "A18"),
    (0x10, 0x20, "1032"),
};

var originalCulture = CultureInfo.CurrentCulture;
try
{
    foreach (var culture in new[] { "en-US", "de-DE" })
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        foreach (var (major, minor, expected) in versions)
        {
            var reply = new DecodedMessage(0x09, 0, 0x5E, 0x08, new[] { major, minor });
            var actual = MidiTargetDevice.DecodeVersion(reply);
            Check($"{culture} {major:X2} {minor:X2}: expected {expected}, got {actual}",
                actual == expected);
        }
    }
}
finally
{
    CultureInfo.CurrentCulture = originalCulture;
}

foreach (var payload in new[] { Array.Empty<byte>(), new byte[] { 0x01 } })
{
    try
    {
        MidiTargetDevice.DecodeVersion(new DecodedMessage(0x09, 0, 0x5E, 0x08, payload));
        Check($"Reject truncated {payload.Length}-byte version", false);
    }
    catch (InvalidOperationException)
    {
        Check($"Reject truncated {payload.Length}-byte version", true);
    }
}

foreach (var failure in failures)
    Console.Error.WriteLine($"FAIL: {failure}");
Console.WriteLine($"{checks - failures.Count}/{checks} checks passed.");
return failures.Count == 0 ? 0 : 1;
