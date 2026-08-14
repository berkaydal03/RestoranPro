using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace RestoranAPI.Altyapi
{
    public class YetkiKontrol : ActionFilterAttribute
    {
        private string[] izinliRoller;

        public YetkiKontrol(params string[] roller)
        {
            izinliRoller = roller;
        }

        public override void OnActionExecuting(ActionExecutingContext baglam)
        {
            string rol = baglam.HttpContext.Session.GetString("Rol");

            if (rol == null)
            {
                baglam.Result = new UnauthorizedObjectResult("Oturum açmanız gerekiyor.");
                return;
            }

            if (izinliRoller.Length > 0 && !izinliRoller.Contains(rol))
            {
                baglam.Result = new ObjectResult("Bu işlem için yetkiniz bulunmuyor.")
                {
                    StatusCode = 403
                };
                return;
            }

            base.OnActionExecuting(baglam);
        }
    }
}