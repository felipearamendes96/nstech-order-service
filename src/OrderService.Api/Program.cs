using FluentValidation;
using OrderService.Api.Auth;
using OrderService.Api.Errors;
using OrderService.Api.Orders;
using OrderService.Application.Orders;
using OrderService.Infrastructure;
using OrderService.Infrastructure.Persistence;

// Em um contêiner, a API é o processo 1, que o Linux não deixa abortar: sem isto, uma falha de subida
// deixaria o processo preso, gastando CPU, em vez de encerrar. A causa já foi registrada no log.
AppDomain.CurrentDomain.UnhandledException += (_, _) => Environment.Exit(1);

var builder = WebApplication.CreateBuilder(args);

// Nenhum pedido legítimo se aproxima de 1 MB.
builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = 1024 * 1024);

builder.Services.AddOptions<DatabaseOptions>().BindConfiguration(DatabaseOptions.SectionName);
builder.Services.AddInfrastructure();
builder.Services.AddTokenAuthentication();
builder.Services.AddScoped<CreateOrderHandler>();
builder.Services.AddScoped<ConfirmOrderHandler>();
builder.Services.AddScoped<CancelOrderHandler>();
builder.Services.AddValidatorsFromAssemblyContaining<Program>(includeInternalTypes: true);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
// Fora de desenvolvimento, o padrão é devolver 400 sem corpo, e o tratador de erros não seria chamado.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages(context =>
    ApiProblem.FromStatusCode(context.HttpContext.Response.StatusCode).ExecuteAsync(context.HttpContext));
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapOrderEndpoints();

app.Run();
