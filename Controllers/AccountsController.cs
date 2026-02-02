using BankLite.Api.Dtos;
using BankLite.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace BankLite.Api.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/[controller]")]
    public class AccountsController : ControllerBase
    {
        private readonly AccountService _svc;

        public AccountsController(AccountService svc) => _svc = svc;

        private bool TryGetUserId(out int userId)
        {
            userId = 0;
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(userIdStr, out userId);
        }

        [HttpGet]
        public async Task<ActionResult<List<AccountResponse>>> List()
        {
            if (!TryGetUserId(out var userId))
                return Unauthorized("Invalid or missing user id claim.");

            var res = await _svc.ListAsync(userId);
            return Ok(res);
        }

        // ⚠️ VULNERABILITY: IDOR (Insecure Direct Object Reference)
        // Bu endpoint bilerek güvensiz - userId JWT'den değil URL'den alınıyor!
        [HttpGet("user/{userId:int}")]
        public async Task<ActionResult<List<AccountResponse>>> GetUserAccounts(int userId)
        {
            // 🔴 KRITIK AÇIK: userId'yi doğrudan URL'den alıp, JWT token ile doğrulamıyor!
            // Kemal, Edibe'nin user ID'sini bilirse onun hesaplarına erişebilir
            var res = await _svc.ListAsync(userId);
            return Ok(res);
        }

        [HttpPost]
        public async Task<ActionResult<AccountResponse>> Create([FromBody] CreateAccountRequest req)
        {
            if (!TryGetUserId(out var userId))
                return Unauthorized("Invalid or missing user id claim.");

            try
            {
                var res = await _svc.CreateAsync(userId, req);
                return Ok(res);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPost("{id:int}/close")]
        public async Task<ActionResult> Close(int id)
        {
            if (!TryGetUserId(out var userId))
                return Unauthorized("Invalid or missing user id claim.");

            try
            {
                await _svc.CloseAsync(userId, id);
                return Ok(new { ok = true });
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
