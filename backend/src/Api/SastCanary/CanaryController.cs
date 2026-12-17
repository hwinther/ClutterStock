// Test only (reusable-workflows#327): deliberately vulnerable code to compare SAST coverage. Do not merge.
using System.Diagnostics;
using System.Runtime.Serialization.Formatters.Binary;
using System.Security.Cryptography;
using System.Xml;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace Api.SastCanary;

[ApiController]
[Route("canary")]
public class CanaryController(CanaryDbContext db, CanaryService service, HttpClient http) : ControllerBase
{
    // 1. SQL injection, same file (ADO.NET)
    [HttpGet("sql")]
    public object Sql([FromQuery] string id)
    {
        using var conn = new SqlConnection("Server=x");
        using var cmd = new SqlCommand("SELECT * FROM Items WHERE Id = '" + id + "'", conn);
        return cmd.ExecuteScalar()!;
    }

    // 2. SQL injection, same file (EF Core raw SQL with interpolation into a raw string)
    [HttpGet("ef")]
    public object Ef([FromQuery] string name) =>
        db.Items.FromSqlRaw("SELECT * FROM Items WHERE Name = '" + name + "'").ToList();

    // 3. SQL injection across files: the sink is in CanaryService.cs
    [HttpGet("ef-crossfile")]
    public object EfCrossFile([FromQuery] string name) => service.FindByName(name);

    // 4. Command injection
    [HttpGet("cmd")]
    public object Cmd([FromQuery] string arg) => Process.Start("sh", "-c " + arg)!.Id;

    // 5. Command injection across files
    [HttpGet("cmd-crossfile")]
    public object CmdCrossFile([FromQuery] string arg) => service.Run(arg);

    // 6. Path traversal
    [HttpGet("file")]
    public string ReadFile([FromQuery] string name) => System.IO.File.ReadAllText(Path.Combine("/data", name));

    // 7. Open redirect
    [HttpGet("redirect")]
    public IActionResult Go([FromQuery] string returnUrl) => Redirect(returnUrl);

    // 8. SSRF
    [HttpGet("fetch")]
    public async Task<string> Fetch([FromQuery] string url) => await http.GetStringAsync(url);

    // 9. Insecure deserialization
    [HttpPost("deserialize")]
    public object Deserialize()
    {
#pragma warning disable SYSLIB0011
        var formatter = new BinaryFormatter();
        return formatter.Deserialize(Request.Body);
#pragma warning restore SYSLIB0011
    }

    // 10. XXE
    [HttpPost("xml")]
    public string Xml([FromBody] string xml)
    {
        var doc = new XmlDocument { XmlResolver = new XmlUrlResolver() };
        doc.LoadXml(xml);
        return doc.InnerText;
    }

    // 11. Weak hashing and weak cipher
    [HttpGet("hash")]
    public string Hash([FromQuery] string value)
    {
        var md5 = MD5.HashData(System.Text.Encoding.UTF8.GetBytes(value));
        using var des = DES.Create();
        return Convert.ToHexString(md5) + des.KeySize;
    }

    // 12. JWT validation turned off
    public static TokenValidationParameters Jwt() => new()
    {
        ValidateIssuer = false,
        ValidateAudience = false,
        ValidateLifetime = false,
        ValidateIssuerSigningKey = false,
        RequireSignedTokens = false,
    };

    // 13. Unvalidated regex from user input (ReDoS)
    [HttpGet("regex")]
    public bool MatchRegex([FromQuery] string pattern, [FromQuery] string input) =>
        System.Text.RegularExpressions.Regex.IsMatch(input, pattern);

    // 14. Hard-coded credential in a connection string
    public static SqlConnection Admin() => new("Server=db;User Id=sa;Password=Canary-Not-Real-123;");
}
