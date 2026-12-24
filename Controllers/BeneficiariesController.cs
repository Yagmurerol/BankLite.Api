using BankLite.Api.Dtos;
using BankLite.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace BankLite.Api.Controllers
{
    public class BeneficiariesController : ApiController
    {
        private readonly BeneficiaryService _svc;
        public BeneficiariesController(BeneficiaryService svc) => _svc = svc;

        [HttpGet]
        public async Task<ActionResult<List<BeneficiaryDto>>> List() => Ok(await _svc.ListAsync(UserId));

        [HttpPost]
        public async Task<ActionResult<BeneficiaryDto>> Add(AddBeneficiaryRequest req) => Ok(await _svc.AddAsync(UserId, req));

        [HttpDelete("{id:int}")]
        public async Task<ActionResult> Remove(int id)
        {
            await _svc.RemoveAsync(UserId, id);
            return NoContent();
        }
    }
}
