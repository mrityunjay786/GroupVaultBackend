using GroupVaultBackend.Services;

Console.WriteLine("=== GROUPVAULT AUDIT SYSTEM ===\n");

Console.Write("Tenant Code (e.g., SHARMA_CA): ");
string tenantCode = Console.ReadLine() ?? "";

Console.Write("Username: ");
string username = Console.ReadLine() ?? "";

Console.Write("Password: ");
string password = Console.ReadLine() ?? "";

var authService = new AuthService();
var session = await authService.LoginAsync(tenantCode, username, password);

if (session == null)
{
    Console.WriteLine("\nAccess Denied! Invalid credentials.");
}
else
{
    Console.WriteLine($"\nWelcome, {session.FullName}!");
    Console.WriteLine($"Organization: {session.TenantName} ({session.TenantCode})");
    Console.WriteLine($"Role: {session.Role}");
}