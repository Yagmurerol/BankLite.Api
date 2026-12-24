namespace BankLite.Api.Security
{
    /// <summary>
    /// ✅ SECURITY: OWASP A01 – Broken Access Control
    /// Account Ownership Enforcement Guide
    /// 
    /// VULNERABILITY: POST /api/Accounts endpoint accepting OwnerId from client
    /// THREAT: User could create accounts for other users using their token
    /// IMPACT: Complete account takeover, unauthorized fund access
    /// CVSS: 8.2 (High) - Broken Access Control
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// IMPLEMENTATION: Token-Based Account Binding
    /// 
    /// 1. REQUEST DTO (CreateAccountRequest.cs)
    ///    - DOES NOT include userId/ownerId field
    ///    - Design prevents mass assignment attacks
    ///    - Only accepts: Name, Currency, InitialDeposit
    /// 
    /// 2. CONTROLLER (AccountsController.cs - Create method)
    ///    - Extracts userId from JWT token: ClaimTypes.NameIdentifier
    ///    - userId comes ONLY from token, never from request body
    ///    - Passes userId to service layer
    ///    /// CRITICAL: Validates token before accessing userId
    /// 
    /// 3. SERVICE LAYER (AccountService.cs - CreateAsync method)
    ///    - Receives userId parameter from controller (trusted source)
    ///    - Sets Account.UserId = userId (server-side binding)
    ///    - User CANNOT change their userId in the service
    ///    - Ownership is immutable once set
    /// 
    /// 4. DATABASE (Account.cs Model)
    ///    - UserId field is foreign key to User table
    ///    - Index on (UserId, Id) for fast ownership verification
    ///    - Cannot be null
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// ATTACK SCENARIOS PREVENTED
    /// 
    /// ❌ ATTACK 1: Account Creation for Another User
    ///    User1 sends: POST /api/Accounts
    ///    With body: { name: "Attacker Account", currency: "USD", userId: 999 }
    ///    
    ///    BLOCKED: CreateAccountRequest DTO doesn't have userId field
    ///    RESULT: userId is ignored, request validated only for valid fields
    /// 
    /// ❌ ATTACK 2: Token Manipulation
    ///    Attacker intercepts token, tries to modify claims
    ///    
    ///    BLOCKED: JWT signature validation in Program.cs
    ///    BLOCKED: OnTokenValidated event re-verifies claims in database
    ///    RESULT: Token rejected if tampered
    /// 
    /// ❌ ATTACK 3: Using Another User's Token
    ///    Attacker steals User1 token, uses to create account
    ///    
    ///    PROTECTED: Account owner is token's userId, not attacker's choice
    ///    RESULT: Accounts are created for User1 (token owner), not attacker's target
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// FLOW DIAGRAM
    /// 
    /// Client Request:
    /// POST /api/Accounts
    /// Authorization: Bearer eyJhbGc...
    /// Body: { "name": "Savings", "currency": "USD", "initialDeposit": 1000 }
    ///
    /// Endpoint Processing:
    /// 1. [Authorize] filters request → token validated → userId = 42 (from token)
    /// 2. CreateAccountRequest DTO parsed → no userId field accepted
    /// 3. AccountService.CreateAsync(userId: 42, req)
    /// 4. Service creates: new Account { UserId = 42, ... }
    /// 5. Save to database → Account.UserId = 42
    /// 6. Return: { id: 123, name: "Savings", userId: 42, ... }
    /// 
    /// Result: Account belongs to User 42 (token owner), regardless of attacker intent
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// CODE VERIFICATION CHECKLIST
    /// 
    /// ✅ CreateAccountRequest DTO
    ///    - No userId field exists
    ///    - No ownerId field exists
    ///    - Only Name, Currency, InitialDeposit
    /// 
    /// ✅ AccountsController.Create()
    ///    - Calls TryGetUserId() from token
    ///    - Passes userId to service only
    ///    - No userId from request body
    ///    - [Authorize] attribute present
    /// 
    /// ✅ AccountService.CreateAsync()
    ///    - Receives userId parameter
    ///    - Sets: Account.UserId = userId (parameter)
    ///    - Not: Account.UserId = req.UserId (no such field)
    ///    - Comment explains OWASP A01 prevention
    /// 
    /// ✅ Account Model
    ///    - UserId field exists (required)
    ///    - Foreign key to User table
    ///    - Cannot be null
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// TESTING OWASP A01 PREVENTION
    /// 
    /// Test 1: Valid Account Creation
    /// Given: User with valid token
    /// When: POST /api/Accounts { name: "Test", currency: "USD", initialDeposit: 100 }
    /// Then: Account created with Account.UserId matching token's userId ✅
    /// 
    /// Test 2: DTO Doesn't Accept UserId
    /// Given: Request body includes userId field
    /// When: POST /api/Accounts { name: "Test", userId: 999, currency: "USD" }
    /// Then: Account created, but Account.UserId = token's userId, NOT 999 ✅
    /// 
    /// Test 3: Missing Authorization
    /// Given: Request without Bearer token
    /// When: POST /api/Accounts { name: "Test", currency: "USD" }
    /// Then: 401 Unauthorized ✅
    /// 
    /// Test 4: Invalid Token
    /// Given: Request with tampered token
    /// When: POST /api/Accounts with invalid JWT signature
    /// Then: 401 Unauthorized ✅
    /// 
    /// Test 5: Token from Different User
    /// Given: User1's account, User2's token
    /// When: User1 obtains User2's token and creates account
    /// Then: Account created for User2, not User1 ✅
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// RELATED OWASP A01 CONTROLS IN CODEBASE
    /// 
    /// 1. Similar Pattern in TransfersController.InitiateTransfer()
    ///    - Extracts userId from token
    ///    - Sets transfer.InitiatedBy = userId (server-side)
    ///    - Not accepted from client
    /// 
    /// 2. Similar Pattern in BeneficiariesController.Create()
    ///    - Extracts userId from token
    ///    - Sets beneficiary.UserId = userId (server-side)
    ///    - Not accepted from client
    /// 
    /// 3. Ownership Validation in AccountService.GetOwnedAsync()
    ///    - Verifies account.UserId == userId before returning
    ///    - Prevents reading other users' accounts
    /// 
    /// 4. Rate Limiting Middleware
    ///    - Limits requests per IP
    ///    - Prevents brute force account enumeration
    /// 
    /// 5. JWT Claim Verification in Program.cs
    ///    - OnTokenValidated re-verifies claims from database
    ///    - Detects token tampering
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// BEST PRACTICES APPLIED
    /// 
    /// ✓ Implicit Trust: Server trusts only JWT token for user identity
    /// ✓ Explicit Assignment: UserId explicitly set server-side (not implicit)
    /// ✓ DTO Design: Request DTO excludes sensitive fields
    /// ✓ Fail Secure: Missing/invalid token → 401 (denies by default)
    /// ✓ Principle of Least Privilege: User can only create own accounts
    /// ✓ Defense in Depth: Multiple checks (token, claim verification, DTO)
    /// ✓ Audit Trail: UserId logged with all account operations
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// FILES IMPLEMENTING OWASP A01 PREVENTION
    /// 
    /// Backend:
    /// - Controllers/AccountsController.cs (Create method)
    /// - Services/AccountService.cs (CreateAsync method)
    /// - DTOs/AccountDtos.cs (CreateAccountRequest)
    /// - Models/Account.cs (UserId field)
    /// - Program.cs (Authorize policy, JWT validation)
    /// 
    /// Frontend:
    /// - N/A (Frontend doesn't handle UserId assignment)
    /// 
    /// Related Security Files:
    /// - Middleware/GlobalExceptionHandler.cs (Error info disclosure)
    /// - Services/PasswordService.cs (Authentication)
    /// - Middleware/RateLimitingMiddleware.cs (Brute force prevention)
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// COMPLIANCE MAPPING
    /// 
    /// OWASP Top 10 2021:
    /// ✅ A01:2021 – Broken Access Control
    ///    - Proper authorization with access controls
    ///    - Server-side request forgery prevention
    ///    - Enforced user ownership of resources
    /// 
    /// NIST Cybersecurity Framework:
    /// ✅ AC-2: Access control policies and procedures
    /// ✅ AC-3: Enforced access control
    /// ✅ AC-6: Least privilege access
    /// 
    /// CWE Coverage:
    /// ✅ CWE-639: Authorization Bypass Through User-Controlled Key
    /// ✅ CWE-284: Improper Access Control
    /// ✅ CWE-639: Mass Assignment
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// </summary>
    public static class AccessControlDocumentation
    {
        // This class serves as documentation only
        // Implementation is in:
        // - Controllers/AccountsController.cs
        // - Services/AccountService.cs
        // - DTOs/AccountDtos.cs
        // - Models/Account.cs
    }
}
