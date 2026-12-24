using BankLite.Api.Dtos;
using BankLite.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace BankLite.Api.Controllers
{
    public class AccountsController : ApiController
    {
        private readonly AccountService _svc;
        public AccountsController(AccountService svc) => _svc = svc;

        [HttpGet]
        public async Task<ActionResult<List<AccountResponse>>> List() => Ok(await _svc.ListAsync(UserId));

        [HttpPost]
        public async Task<ActionResult<AccountResponse>> Create(CreateAccountRequest req) => Ok(await _svc.CreateAsync(UserId, req));

        [HttpPost("{id:int}/close")]
        public async Task<ActionResult> Close(int id)
        {
            await _svc.CloseAsync(UserId, id);
            return NoContent();
        }
    }
}
