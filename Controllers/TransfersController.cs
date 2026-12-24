using BankLite.Api.Dtos;
using BankLite.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BankLite.Api.Controllers
{
    public class TransfersController : ApiController
    {
        private readonly TransferService _svc;
        private readonly ReceiptService _receipts;

        public TransfersController(TransferService svc, ReceiptService receipts)
        {
            _svc = svc;
            _receipts = receipts;
        }

        [HttpGet]
        public async Task<ActionResult<List<TransferResponse>>> List() => Ok(await _svc.ListAsync(UserId));

        [EnableRateLimiting("money")]
        [HttpPost("initiate")]
        public async Task<ActionResult<InitiateTransferResponse>> Initiate(
            InitiateTransferRequest req,
            [FromHeader(Name = "X-Idempotency-Key")] string? idempotencyKey)
            => Ok(await _svc.InitiateAsync(UserId, req, idempotencyKey));

        [EnableRateLimiting("money")]
        [HttpPost("{id:int}/confirm")]
        public async Task<ActionResult<ConfirmTransferResponse>> Confirm(int id, ConfirmTransferRequest req)
        {
            var t = await _svc.CompleteAsync(UserId, id, req.OtpCode);
            return Ok(new ConfirmTransferResponse(t.Id, t.Status.ToString()));
        }

        [HttpGet("{id:int}/receipt")]
        public async Task<ActionResult> Receipt(int id)
        {
            var transfer = await _svc.GetOwnedAsync(UserId, id);
            var receipt = await _receipts.GetByTransferIdAsync(transfer.Id) ?? throw new NotFoundException("Dekont bulunamadı.");
            return Ok(new { receipt.ReceiptNo, receipt.CreatedAt, receipt.TransferId, receipt.ContentJson });
        }
    }
}
