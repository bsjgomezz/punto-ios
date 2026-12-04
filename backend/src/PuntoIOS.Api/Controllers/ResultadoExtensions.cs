using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Results;

namespace PuntoIOS.Api.Controllers;

public static class ResultadoExtensions
{
    /// <summary>
    /// Convierte un error de negocio en una respuesta ProblemDetails con el código HTTP correspondiente.
    /// <see cref="TipoError.DemasiadasSolicitudes"/> → 429; si <c>Datos</c> trae <see cref="Error.ClaveReintentarEnSegundos"/>
    /// (int), además va en el encabezado Retry-After (y queda también en el cuerpo, como el resto de <c>Datos</c>).
    /// </summary>
    public static ObjectResult ToProblem(this Error error)
    {
        var status = error.Tipo switch
        {
            TipoError.NoEncontrado => StatusCodes.Status404NotFound,
            TipoError.Conflicto => StatusCodes.Status409Conflict,
            TipoError.EntidadNoProcesable => StatusCodes.Status422UnprocessableEntity,
            TipoError.DemasiadasSolicitudes => StatusCodes.Status429TooManyRequests,
            TipoError.Prohibido => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status400BadRequest,
        };

        var problem = new ProblemDetails { Status = status, Title = error.Mensaje };
        problem.Extensions["codigo"] = error.Codigo;
        foreach (var (clave, valor) in error.Datos ?? new Dictionary<string, object?>())
        {
            problem.Extensions[clave] = valor;
        }

        if (error.Tipo == TipoError.DemasiadasSolicitudes
            && error.Datos?.GetValueOrDefault(Error.ClaveReintentarEnSegundos) is int segundos)
        {
            return new ProblemaConReintento(problem, segundos) { StatusCode = status };
        }

        return new ObjectResult(problem) { StatusCode = status };
    }

    /// <summary>ProblemDetails que además escribe el encabezado Retry-After (en segundos) antes de responder.</summary>
    private sealed class ProblemaConReintento(ProblemDetails problema, int segundos) : ObjectResult(problema)
    {
        public override Task ExecuteResultAsync(ActionContext context)
        {
            context.HttpContext.Response.Headers.RetryAfter = segundos.ToString(CultureInfo.InvariantCulture);
            return base.ExecuteResultAsync(context);
        }
    }
}
