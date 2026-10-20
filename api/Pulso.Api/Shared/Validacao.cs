using FluentValidation;

namespace Pulso.Api.Shared;

public static class Validacao
{
    /// <summary>
    /// Valida o corpo da requisição com o validator do tipo antes de chegar no endpoint.
    /// Se tiver erro, responde 400 com a lista de campos (ProblemDetails).
    /// </summary>
    public static RouteHandlerBuilder Validar<T>(this RouteHandlerBuilder rota) =>
        rota.AddEndpointFilter(async (contexto, proximo) =>
        {
            var corpo = contexto.Arguments.OfType<T>().FirstOrDefault();
            var validator = contexto.HttpContext.RequestServices.GetRequiredService<IValidator<T>>();

            if (corpo is not null)
            {
                var resultado = await validator.ValidateAsync(corpo);
                if (!resultado.IsValid)
                    return Results.ValidationProblem(resultado.ToDictionary());
            }

            return await proximo(contexto);
        });
}
