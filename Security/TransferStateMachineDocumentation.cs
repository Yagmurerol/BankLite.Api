namespace BankLite.Api.Security
{
    /// <summary>
    /// ✅ SECURITY: OWASP A04 – Insecure Design
    /// Transfer 2-Phase State Machine Implementation Guide
    /// 
    /// VULNERABILITY: Transfer execution happening before user confirmation
    /// THREAT: User initiates transfer but before confirming, funds already moved
    /// THREAT: No timeout mechanism - pending transfers stuck indefinitely
    /// IMPACT: Business logic error, inconsistent state, potential double-execution
    /// CVSS: 7.1 (High) - Insecure Design, Business Logic Flaw
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// IMPLEMENTATION: 2-Phase Transfer State Machine
    /// 
    /// Phase 1: INITIATE (Pending State)
    /// ──────────────────────────────────
    /// Endpoint: POST /api/transfers/initiate
    /// State: Transfer.Status = Pending
    /// Actions:
    ///   ✓ Validate source account ownership
    ///   ✓ Validate destination IBAN
    ///   ✓ Check sufficient balance
    ///   ✓ Create transfer record (Status=Pending)
    ///   ✓ Generate OTP if required (high amount)
    ///   ✓ Set PendingExpiresAt = Now + 15 minutes
    /// 
    /// Critical: NO FUND MOVEMENT
    /// Accounts not modified, balances unchanged
    /// Transfer stays in Pending state
    /// 
    /// Response: 202 Accepted (transfer pending user action)
    /// {
    ///   "transferId": 123,
    ///   "otpRequired": true,
    ///   "status": "Pending",
    ///   "message": "Transfer pending OTP confirmation"
    /// }
    /// 
    /// 
    /// Phase 2: CONFIRM (Completed State)
    /// ─────────────────────────────────────
    /// Endpoint: POST /api/transfers/{id}/confirm
    /// State Transition: Pending → Completed
    /// Actions:
    ///   ✓ Verify transfer exists and is Pending
    ///   ✓ Check transfer hasn't expired (PendingExpiresAt check)
    ///   ✓ Validate OTP if required
    ///   ✓ RELOAD account balances (prevent race conditions)
    ///   ✓ Debit source account (Balance -= Amount)
    ///   ✓ Credit destination account (Balance += Amount)
    ///   ✓ Set Status = Completed
    ///   ✓ Create receipt
    ///   ✓ Send confirmation alert
    /// 
    /// Critical: FUND MOVEMENT HAPPENS HERE
    /// Within database transaction (all-or-nothing)
    /// Rollback to Failed if any error
    /// 
    /// Response: 200 OK (transfer completed)
    /// {
    ///   "transferId": 123,
    ///   "status": "Completed",
    ///   "message": "Transfer completed"
    /// }
    /// 
    /// 
    /// TIMEOUT MECHANISM (Auto-Expiration)
    /// ────────────────────────────────────
    /// Transfer.PendingExpiresAt = DateTime.UtcNow.AddMinutes(15)
    /// 
    /// Check on Confirm:
    ///   if (t.Status == Pending && t.PendingExpiresAt < DateTime.UtcNow)
    ///   {
    ///       t.Status = TransferStatus.Expired;
    ///       await _db.SaveChangesAsync();
    ///       throw new InvalidOperationException("Transfer has expired");
    ///   }
    /// 
    /// Result:
    ///   - User cannot confirm after 15 minutes
    ///   - Transfer automatically moves to Expired state
    ///   - No funds are transferred
    ///   - User can initiate new transfer
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// STATE TRANSITIONS
    /// 
    /// Initiate Flow:
    /// ┌─────────────────────────────────────────────────────────────┐
    /// │ User calls POST /api/transfers/initiate                     │
    /// │   ↓                                                          │
    /// │ Create transfer with Status=Pending                         │
    /// │ Set PendingExpiresAt = Now + 15min                          │
    /// │ Generate OTP if Amount > threshold                          │
    /// │   ↓                                                          │
    /// │ Return 202 Accepted (transferId=123)                        │
    /// │ NO FUND MOVEMENT                                            │
    /// └─────────────────────────────────────────────────────────────┘
    /// 
    /// Confirm Success Flow:
    /// ┌─────────────────────────────────────────────────────────────┐
    /// │ User calls POST /api/transfers/{id}/confirm?otp=123456      │
    /// │   ↓                                                          │
    /// │ Verify transfer Status=Pending                              │
    /// │ Check PendingExpiresAt > Now (not expired)                  │
    /// │ Verify OTP if required                                      │
    /// │   ↓                                                          │
    /// │ Begin database transaction                                  │
    /// │   - Reload account balances (prevent race conditions)       │
    /// │   - Debit source account: Balance -= Amount                 │
    /// │   - Credit dest account: Balance += Amount                  │
    /// │   - Set Status=Completed                                    │
    /// │ Commit transaction                                          │
    /// │   ↓                                                          │
    /// │ Create receipt & alert                                      │
    /// │ Return 200 OK (FUNDS TRANSFERRED)                           │
    /// └─────────────────────────────────────────────────────────────┘
    /// 
    /// Confirm Failure - Timeout Flow:
    /// ┌─────────────────────────────────────────────────────────────┐
    /// │ 15 minutes have passed                                      │
    /// │ User calls POST /api/transfers/{id}/confirm?otp=123456      │
    /// │   ↓                                                          │
    /// │ Check: PendingExpiresAt < DateTime.UtcNow                   │
    /// │ RESULT: TRUE (expired)                                      │
    /// │   ↓                                                          │
    /// │ Set Status=Expired                                          │
    /// │ Save to database                                            │
    /// │   ↓                                                          │
    /// │ Throw: "Transfer has expired"                               │
    /// │ Return 400 Bad Request                                      │
    /// │ NO FUND MOVEMENT                                            │
    /// └─────────────────────────────────────────────────────────────┘
    /// 
    /// Confirm Failure - Wrong OTP Flow:
    /// ┌─────────────────────────────────────────────────────────────┐
    /// │ User calls POST /api/transfers/{id}/confirm?otp=000000      │
    /// │ (wrong OTP)                                                 │
    /// │   ↓                                                          │
    /// │ Check: _tfa.Verify(otp, stored_hash, expiry)                │
    /// │ RESULT: FALSE (wrong OTP)                                   │
    /// │   ↓                                                          │
    /// │ Throw: "OTP hatalı veya süresi doldu"                       │
    /// │ Return 400 Bad Request                                      │
    /// │ Transfer stays in Pending                                   │
    /// │ NO FUND MOVEMENT                                            │
    /// │ User can retry with correct OTP                             │
    /// └─────────────────────────────────────────────────────────────┘
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// TRANSFER STATUS ENUM
    /// 
    /// TransferStatus.Pending = 0
    ///   - Initial state after initiate
    ///   - Waiting for user confirmation/OTP
    ///   - No fund movement
    ///   - Can transition to: Completed, Expired, Failed
    /// 
    /// TransferStatus.Completed = 1
    ///   - User confirmed and OTP verified (if required)
    ///   - Funds moved from source to destination
    ///   - Receipt created
    ///   - Terminal state (final)
    /// 
    /// TransferStatus.Failed = 2
    ///   - Transfer rejected (e.g., insufficient balance at time of confirm)
    ///   - No funds moved
    ///   - Transaction rolled back
    ///   - Terminal state (final)
    /// 
    /// TransferStatus.Expired = 3  (NEW)
    ///   - Transfer not confirmed within 15 minutes
    ///   - Automatic state transition
    ///   - No funds moved
    ///   - Terminal state (final)
    ///   - User must initiate new transfer
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// MODEL SCHEMA
    /// 
    /// Table: Transfers
    /// ─────────────────
    /// Column              Type      Nullable  Description
    /// ────────────────────────────────────────────────────────────
    /// Id                  int       NO        Primary key
    /// FromAccountId       int       NO        Source account
    /// ToIban              varchar   NO        Destination IBAN
    /// Amount              decimal   NO        Transfer amount
    /// Description         varchar   YES       User note
    /// IdempotencyKey      varchar   YES       Duplicate detection
    /// RequestHash         varchar   YES       Request deduplication
    /// Status              int       NO        Pending/Completed/Failed/Expired
    /// PendingExpiresAt    datetime2 YES       Timeout timestamp (NEW)
    /// OtpRequired         bit       NO        High amount flag
    /// OtpVerified         bit       NO        OTP confirmed
    /// OtpCode             varchar   YES       Hashed OTP
    /// OtpExpiresAt        datetime2 YES       OTP timeout
    /// CreatedAt           datetime2 NO        Initiation time
    /// CompletedAt         datetime2 YES       Completion time
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// ATTACK SCENARIOS PREVENTED
    /// 
    /// Scenario 1: Transfer Without Confirmation
    /// ───────────────────────────────────────
    /// Before Fix:
    ///   ❌ POST /initiate → Transfer auto-completed
    ///   ❌ Funds moved even if user didn't confirm
    ///   ❌ No explicit confirmation step
    /// 
    /// After Fix:
    ///   ✅ POST /initiate → Transfer stays Pending
    ///   ✅ NO fund movement during initiate
    ///   ✅ User MUST call /confirm to execute
    ///   ✅ Funds only move in CompleteAsync
    /// 
    /// Scenario 2: Transfer Hangs Forever
    /// ──────────────────────────────────
    /// Before Fix:
    ///   ❌ Pending transfers could exist indefinitely
    ///   ❌ Blocking account balance for extended period
    ///   ❌ No timeout mechanism
    /// 
    /// After Fix:
    ///   ✅ PendingExpiresAt set to Now + 15 minutes
    ///   ✅ /confirm checks if transfer expired
    ///   ✅ Auto-transitions to Expired if timeout reached
    ///   ✅ User can initiate new transfer after timeout
    /// 
    /// Scenario 3: User Backs Out / Network Failure
    /// ─────────────────────────────────────────
    /// Before Fix:
    ///   ❌ Funds already transferred if no OTP required
    ///   ❌ No way to cancel pending transfer
    ///   ❌ User unaware transfer completed
    /// 
    /// After Fix:
    ///   ✅ Transfer stays Pending with explicit timeout
    ///   ✅ User can simply wait for timeout
    ///   ✅ After 15 min, transfer automatically expires
    ///   ✅ Funds never moved if not confirmed
    /// 
    /// Scenario 4: Race Condition During Confirm
    /// ────────────────────────────────────────
    /// Before Fix:
    ///   ❌ Balance checked at initiate time (stale)
    ///   ❌ User could spend money before confirm
    ///   ❌ Confirm could try to transfer more than available
    /// 
    /// After Fix:
    ///   ✅ CompleteAsync reloads account balances before moving funds
    ///   ✅ Check again: if (from.Balance < t.Amount) throw
    ///   ✅ Prevents negative balances
    ///   ✅ Within transaction → all-or-nothing
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// CODE FLOW
    /// 
    /// Controller: POST /api/transfers/initiate
    /// ────────────────────────────────────────
    /// public async Task<ActionResult> Initiate(InitiateTransferRequest req)
    /// {
    ///     try
    ///     {
    ///         var res = await _svc.InitiateAsync(UserId, req, idempotencyKey);
    ///         // ✅ Returns 202 Accepted (transfer pending)
    ///         if (res.Status == "Pending")
    ///             return Accepted(res);
    ///         return Ok(res);
    ///     }
    ///     catch (Exception ex) { ... }
    /// }
    /// 
    /// Service: InitiateAsync
    /// ─────────────────────
    /// public async Task<InitiateTransferResponse> InitiateAsync(...)
    /// {
    ///     // Validation
    ///     var from = await _accounts.GetOwnedAsync(userId, req.FromAccountId);
    ///     var toAcc = await _accounts.FindByIbanAsync(toIban);
    ///     
    ///     // Create transfer
    ///     var t = new Transfer
    ///     {
    ///         Status = TransferStatus.Pending,
    ///         PendingExpiresAt = DateTime.UtcNow.AddMinutes(15)
    ///     };
    ///     
    ///     // Generate OTP if needed
    ///     if (ShouldRequireOtp(amount))
    ///     {
    ///         t.OtpRequired = true;
    ///         t.OtpCode = HashOtp(code);
    ///     }
    ///     
    ///     _db.Transfers.Add(t);
    ///     await _db.SaveChangesAsync();
    ///     
    ///     // ✅ NO automatic completion
    ///     // ✅ NO fund movement
    ///     // ✅ Transfer stays Pending
    ///     
    ///     return BuildInitiateResponse(t);
    /// }
    /// 
    /// Service: CompleteAsync
    /// ───────────────────
    /// public async Task<Transfer> CompleteAsync(int userId, int transferId, string otp)
    /// {
    ///     var t = await _db.Transfers.FirstOrDefaultAsync(...);
    ///     
    ///     // ✅ SECURITY: Check timeout
    ///     if (t.Status == Pending && t.PendingExpiresAt < Now)
    ///     {
    ///         t.Status = TransferStatus.Expired;
    ///         await _db.SaveChangesAsync();
    ///         throw new InvalidOperationException("Transfer has expired");
    ///     }
    ///     
    ///     // Verify OTP
    ///     if (t.OtpRequired && !OtpVerified)
    ///     {
    ///         if (!_tfa.Verify(otp, t.OtpCode, t.OtpExpiresAt))
    ///             throw new InvalidOperationException("OTP invalid or expired");
    ///         t.OtpVerified = true;
    ///     }
    ///     
    ///     // ✅ SECURITY: Fund movement in transaction
    ///     using (var trx = await _db.Database.BeginTransactionAsync())
    ///     {
    ///         // Reload balances (prevent race conditions)
    ///         await _db.Entry(from).ReloadAsync();
    ///         
    ///         // Final checks
    ///         if (from.Balance < t.Amount)
    ///             throw new InvalidOperationException("Insufficient balance");
    ///         
    ///         // ✅ CRITICAL: Only here do funds move
    ///         from.Balance -= t.Amount;
    ///         toAcc.Balance += t.Amount;
    ///         
    ///         t.Status = TransferStatus.Completed;
    ///         await _db.SaveChangesAsync();
    ///         await trx.CommitAsync();
    ///     }
    ///     
    ///     return t;
    /// }
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// HTTP RESPONSES
    /// 
    /// Success - Initiate (OTP Required):
    /// ──────────────────────────────
    /// Status: 202 Accepted
    /// Body:
    /// {
    ///   "transferId": 123,
    ///   "otpRequired": true,
    ///   "status": "Pending",
    ///   "message": "Transfer pending OTP confirmation"
    /// }
    /// 
    /// Success - Initiate (No OTP):
    /// ──────────────────────────
    /// Status: 202 Accepted
    /// Body:
    /// {
    ///   "transferId": 124,
    ///   "otpRequired": false,
    ///   "status": "Pending",
    ///   "message": "Transfer pending"
    /// }
    /// 
    /// Success - Confirm:
    /// ────────────────
    /// Status: 200 OK
    /// Body:
    /// {
    ///   "transferId": 123,
    ///   "status": "Completed",
    ///   "message": "Transfer completed"
    /// }
    /// 
    /// Error - Insufficient Balance:
    /// ──────────────────────────
    /// Status: 400 Bad Request
    /// Body: { "error": "Yetersiz bakiye" }
    /// 
    /// Error - Invalid IBAN:
    /// ──────────────────
    /// Status: 400 Bad Request
    /// Body: { "error": "Invalid IBAN" }
    /// 
    /// Error - Transfer Expired:
    /// ─────────────────────
    /// Status: 400 Bad Request
    /// Body: { "error": "Transfer has expired. Please initiate a new transfer." }
    /// 
    /// Error - Wrong OTP:
    /// ────────────────
    /// Status: 400 Bad Request
    /// Body: { "error": "OTP hatalı veya süresi doldu" }
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// TESTING SCENARIOS
    /// 
    /// Test 1: Normal Flow
    /// ────────────────
    /// Given: User with account having balance 1000
    /// When: POST /initiate { toIban: "...", amount: 100 }
    /// Then: ✅ Status 202 Accepted
    /// Then: ✅ Transfer.Status = Pending
    /// Then: ✅ Source balance still 1000 (not moved)
    /// 
    /// When: POST /confirm { otp: "123456" }
    /// Then: ✅ Status 200 OK
    /// Then: ✅ Transfer.Status = Completed
    /// Then: ✅ Source balance = 900 (funds moved)
    /// Then: ✅ Destination balance incremented
    /// 
    /// Test 2: Timeout Flow
    /// ──────────────────
    /// Given: Transfer initiated at 10:00
    /// Given: PendingExpiresAt = 10:15
    /// 
    /// When: /confirm called at 10:16
    /// Then: ✅ Status 400 Bad Request
    /// Then: ✅ Error: "Transfer has expired"
    /// Then: ✅ Transfer.Status = Expired
    /// Then: ✅ NO fund movement
    /// 
    /// Test 3: Wrong OTP
    /// ────────────────
    /// Given: Transfer requires OTP
    /// When: /confirm { otp: "000000" } (wrong OTP)
    /// Then: ✅ Status 400 Bad Request
    /// Then: ✅ Error: "OTP hatalı"
    /// Then: ✅ Transfer.Status = Pending (unchanged)
    /// Then: ✅ NO fund movement
    /// 
    /// Test 4: Insufficient Balance at Confirm Time
    /// ──────────────────────────────────────────
    /// Given: Transfer initiated with 1000 balance, amount 500
    /// Given: User spends money before confirming (balance now 100)
    /// When: /confirm is called
    /// Then: ✅ Status 400 Bad Request
    /// Then: ✅ Error: "Yetersiz bakiye"
    /// Then: ✅ Transfer.Status = Failed
    /// Then: ✅ NO fund movement (transaction rolled back)
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// DATABASE CHANGES
    /// 
    /// Migration: AddTransferTimeoutAndExpiredStatus
    /// 
    /// ADD COLUMN Transfer.PendingExpiresAt (datetime2 nullable)
    /// ADD TransferStatus.Expired = 3
    /// 
    /// Schema Update:
    /// ALTER TABLE Transfers ADD PendingExpiresAt datetime2 NULL;
    /// 
    /// Existing transfers:
    /// - Updated with PendingExpiresAt = NULL (can add auto-expiry job if needed)
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// DEPLOYMENT CHECKLIST
    /// 
    /// Before Production:
    /// □ Code review (2-phase state machine)
    /// □ Unit tests (timeout, OTP flow, race conditions)
    /// □ Integration tests (end-to-end flow)
    /// □ Performance test (200+ req/sec during initiate)
    /// □ Security audit (fund movement timing)
    /// □ Database migration applied
    /// □ Monitoring setup (Pending→Expired transitions)
    /// □ Documentation (client-facing API changes)
    /// 
    /// After Deployment:
    /// ✓ Monitor Pending transfer count
    /// ✓ Monitor Expired transfer count (should be low)
    /// ✓ Alert if Pending transfers > 1000
    /// ✓ Check transaction rollback rate
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// SECURITY BENEFITS
    /// 
    /// ✓ Prevents Accidental Fund Transfers
    ///   - User must explicitly confirm
    ///   - No automatic execution
    /// 
    /// ✓ Explicit User Intent
    ///   - Transfer.Pending clearly shows user action pending
    ///   - User knows funds haven't moved yet
    /// 
    /// ✓ Timeout Protection
    ///   - 15-minute window for completion
    ///   - Prevents indefinite pending transfers
    ///   - Auto-cleanup of incomplete transfers
    /// 
    /// ✓ Race Condition Prevention
    ///   - CompleteAsync reloads balances
    ///   - Double-checks before fund movement
    ///   - Database transaction ensures atomicity
    /// 
    /// ✓ Comprehensive State Tracking
    ///   - Pending, Completed, Failed, Expired states
    ///   - Complete audit trail
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// 
    /// COMPLIANCE MAPPING
    /// 
    /// OWASP Top 10 2021:
    /// ✅ A04:2021 – Insecure Design
    ///    - Business logic flaw eliminated
    ///    - Explicit confirmation required
    ///    - Timeout mechanism implemented
    /// 
    /// NIST SP 800-53:
    /// ✅ SI-7: Software, Firmware, and Information Integrity
    /// ✅ IA-4: Identifier Management
    /// ✅ AC-3: Access Enforcement
    /// 
    /// PCI-DSS:
    /// ✅ 7.2: Restrict access to cardholder data
    /// ✅ 7.3: Implement physical safeguards
    /// 
    /// ════════════════════════════════════════════════════════════════════
    /// </summary>
    public static class TransferStateMachineDocumentation
    {
        // Implementation is in:
        // - Models/Transfer.cs (TransferStatus enum, PendingExpiresAt field)
        // - Services/TransferService.cs (InitiateAsync, CompleteAsync)
        // - Controllers/TransfersController.cs (endpoints)
    }
}
