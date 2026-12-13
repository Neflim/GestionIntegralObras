using GestionIntegralObras.Web.ViewModels.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestionIntegralObras.Web.Controllers.Api
{
    /// <summary>
    /// GET api/estado — no pide ingresar. La app lo usa para comprobar que la dirección
    /// que escribió el usuario es esta web (y no otra cosa que responde en ese puerto).
    /// </summary>
    [Route("api/estado")]
    public class EstadoApiController : ApiBaseController
    {
        /// <summary>Sube cuando la API cambia de forma que una app vieja ya no la entiende.</summary>
        public const int VersionApi = 1;

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Estado() => Ok(new EstadoDto("Gestión Obras", VersionApi));
    }
}
