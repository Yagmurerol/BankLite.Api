using BankLite.Api.Dtos;
using BankLite.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BankLite.Api.Controllers
{
    [EnableRateLimiting("money")]
    public class TermDepositsController : ApiController
    {
        private readonly TermDepositService _svc;
        public TermDepositsController(TermDepositService svc) => _svc = svc;

        [HttpGet]
        public async Task<ActionResult<List<DepositResponse>>> List() => Ok(await _svc.ListAsync(UserId));

        [HttpPost("open")]
        public async Task<ActionResult<DepositResponse>> Open(OpenDepositRequest req) => Ok(await _svc.OpenAsync(UserId, req));

        [HttpPost("{id:int}/close")]
        public async Task<ActionResult<DepositResponse>> Close(int id) => Ok(await _svc.CloseAsync(UserId, id));
    }
}
