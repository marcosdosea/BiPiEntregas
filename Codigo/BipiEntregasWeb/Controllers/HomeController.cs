
using BipiEntregasWeb.Models;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace BipiEntregasWeb.Controllers
{
    public class HomeController : Controller
    {
        // Página inicial do sistema
        public IActionResult Index()
        {
            return View();
        }

        // Tela de abertura da BiPi Entregas
        // GET: Home/Splash
        [HttpGet]
        public IActionResult Home()
        {
            return View();
        }

        [HttpGet]
        public IActionResult AcessoNegado()
        {
            return StatusCode(StatusCodes.Status403Forbidden, "Acesso negado.");
        }

        // Página de privacidade
        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(
            Duration = 0,
            Location = ResponseCacheLocation.None,
            NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id
                    ?? HttpContext.TraceIdentifier
            });
        }
    }
}
