using BankLite.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace BankLite.Api.Controllers
{
    public class AlertsController : ApiController
    {
        private readonly AlertService _alerts;
        public AlertsController(AlertService alerts) => _alerts = alerts;

        [HttpGet]
        public async Task<ActionResult> GetAlerts()
            => Ok((await _alerts.GetUserAlertsAsync(UserId)).Select(a => new
            {
                a.Id, type = a.Type.ToString(), a.Title, a.Message, a.IsRead, a.CreatedAt
            }));

        [HttpPost("{id:int}/read")]
        public async Task<ActionResult> MarkAsRead(int id)
        {
            await _alerts.MarkAsReadAsync(id, UserId);
            return NoContent();
        }

        [HttpDelete("{id:int}")]
        public async Task<ActionResult> DeleteAlert(int id)
        {
            await _alerts.DeleteAlertAsync(id, UserId);
            return NoContent();
        }

        [HttpDelete]
        public async Task<ActionResult> ClearAll()
        {
            await _alerts.ClearAllAlertsAsync(UserId);
            return NoContent();
        }
    }
}
