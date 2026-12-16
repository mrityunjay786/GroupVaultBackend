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
    return;
}

Console.WriteLine($"\nWelcome, {session.FullName} ({session.Role})!");

if (session.Role == "ADMIN")
{
    var adminService = new AdminService();
    bool running = true;

    while (running)
    {
        Console.WriteLine("\n=== ADMIN MENU ===");
        Console.WriteLine("1. Create New User");
        Console.WriteLine("2. List Tenant Users");
        Console.WriteLine("3. View Audit Logs");
        Console.WriteLine("4. Upload & Assign Files");
        Console.WriteLine("0. Exit");
        Console.Write("Choice: ");

        string choice = Console.ReadLine() ?? "";
        switch (choice)
        {
            case "1":
                Console.Write("Full Name: ");
                string fname = Console.ReadLine() ?? "";
                Console.Write("New Username: ");
                string uname = Console.ReadLine() ?? "";
                Console.Write("Temporary Password: ");
                string pass = Console.ReadLine() ?? "";
                Console.Write("Role (ADMIN / USER): ");
                string role = Console.ReadLine() ?? "USER";

                await adminService.CreateUserAsync(session, fname, uname, pass, role);
                break;

            case "2":
                await adminService.ListTenantUsersAsync(session);
                break;

            case "3":
                await adminService.ViewAuditLogsAsync(session);
                break;

            case "4":
                Console.Write("Full path of file to upload (e.g., C:\\test.txt): ");
                string filePath = (Console.ReadLine() ?? "").Trim('"'); // Drag-drop ke quotes hatane ke liye

                Console.Write("Assign to User ID: ");
                int targetUserId = int.Parse(Console.ReadLine() ?? "0");

                adminService.UploadAndAssignFile(session, filePath, targetUserId);
                break;
            case "0":
                running = false;
                break;

            default:
                Console.WriteLine("Invalid option.");
                break;
        }
    }
}
else
{
    var fileService = new FileService();
    bool running = true;

    while (running)
    {
        Console.WriteLine("\n=== USER VAULT MENU ===");
        Console.WriteLine("1. View My Assigned Files");
        Console.WriteLine("2. Download File (with SHA-256 Check)");
        Console.WriteLine("0. Exit");
        Console.Write("Choice: ");

        string choice = Console.ReadLine() ?? "";
        switch (choice)
        {
            case "1":
                fileService.ListMyFiles(session);
                break;

            case "2":
                Console.Write("Enter File ID to download: ");
                int fileId = int.Parse(Console.ReadLine() ?? "0");

                Console.Write("Download folder (press Enter for C:\\GroupVaultDownloads): ");
                string folder = Console.ReadLine() ?? "";
                if (string.IsNullOrWhiteSpace(folder))
                {
                    folder = @"C:\GroupVaultDownloads";
                }

                fileService.DownloadFile(session, fileId, folder);
                break;

            case "0":
                running = false;
                break;

            default:
                Console.WriteLine("Invalid option.");
                break;
        }
    }
}
