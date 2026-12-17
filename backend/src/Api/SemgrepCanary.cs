// Test only (reusable-workflows#327): known-bad patterns the Semgrep job should flag. Do not merge.
using System.Diagnostics;
using System.Security.Cryptography;

namespace Api;

internal static class SemgrepCanary
{
    internal static Process? Run(string userInput) => Process.Start("sh", "-c " + userInput);

    internal static byte[] Hash(byte[] data) => MD5.HashData(data);
}
