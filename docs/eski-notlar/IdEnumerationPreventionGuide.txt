namespace BankLite.Api.Middleware
{
    /// <summary>
    /// ✅ SECURITY: Prevents ID enumeration attacks
    /// Implements defense in depth by:
    /// - Enforcing ownership checks on all user resources
    /// - Minimal ID disclosure in responses
    /// - Using sequential IDs only internally
    /// - Logging unauthorized access attempts
    /// </summary>
    public class IdEnumerationPreventionGuide
    {
        /*
        IMPLEMENTATION CHECKLIST:
        
        ✅ Backend Access Control (Implemented)
        - All resources validated against authenticated user ID
        - Ownership checks before any data access
        - Forbid (403) on unauthorized access attempts
        
        ✅ Minimal ID Disclosure
        - API responses include ID only when absolutely necessary
        - UI never displays internal IDs to users
        - Client uses ID only for internal state management
        
        ✅ Input Validation
        - All ID parameters validated as positive integers
        - Model state validation prevents injection
        
        ✅ Logging
        - Failed authorization attempts logged with timestamp
        - Suspicious ID access patterns can be detected
        
        IMPLEMENTATION EXAMPLES:
        
        1. Service Layer:
           var acc = await _db.Accounts
               .FirstOrDefaultAsync(a => a.Id == accountId && a.UserId == userId);
           if (acc == null) throw new UnauthorizedAccessException();
           
        2. DTO Response:
           public record AccountResponse(
               int Id,  // Internal use only
               string Name,
               string Iban,
               string Currency,
               decimal Balance
           );
           
        3. UI Model:
           export type Account = {
               id: number;  // Stored internally, not shown to user
               name: string;
               balance: number;
               iban: string;
           };
        */
    }
}
