
using Core;
using Core.Service;
using Service;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

// ==========================================
// 1. CONFIGURAÇÃO DO MVC
// ==========================================

builder.Services.AddControllersWithViews();

// ==========================================
// 2. CONFIGURAÇÃO DO BANCO DE DADOS
// ==========================================

builder.Services.AddDbContext<BiPiEntregasContext>(options =>
    options.UseMySQL(
        builder.Configuration.GetConnectionString("BiPiEntregas")
        ?? throw new InvalidOperationException(
            "A conexão BiPiEntregas não foi configurada.")));

// ==========================================
// 3. REGISTRO DOS SERVICES
// ==========================================

builder.Services.AddTransient<IPessoaService, PessoaService>();

builder.Services.AddTransient<
    ISolicitacaoEntregaService,
    SolicitacaoEntregaService>();

builder.Services.AddTransient<IPagamentoService, PagamentoService>();
builder.Services.AddTransient<IGanhosService, GanhosService>();

// Serviço responsável por calcular a rota
// entre origem e destino.
builder.Services.AddTransient<
    IRoteamentoService,
    RoteamentoService>();

// ==========================================
// 4. SERVIÇOS EXTERNOS DE MAPAS
// ==========================================

// Nominatim: converte endereços em coordenadas.
builder.Services.AddHttpClient("Nominatim", client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);

    client.DefaultRequestHeaders.UserAgent.ParseAdd(
        "BiPiEntregasDev/0.1");
});

// OSRM: calcula distância e duração da rota.

builder.Services.AddHttpClient("OSRM", client =>
{
    client.Timeout = TimeSpan.FromSeconds(20);

    client.DefaultRequestHeaders.UserAgent.ParseAdd(
        "BiPiEntregasDev/1.0");

    client.DefaultRequestHeaders.Accept.ParseAdd(
        "application/json");
});


// ==========================================
// 5. AUTOMAPPER
// ==========================================

builder.Services.AddAutoMapper(
    cfg => { },
    typeof(Program).Assembly);

// ==========================================
// 6. CONFIGURAÇÃO DE SESSÃO
// ==========================================

builder.Services.AddDistributedMemoryCache();
builder.Services.AddMemoryCache();

builder.Services.AddSession();

// ==========================================
// 7. AUTENTICAÇÃO POR COOKIE
// ==========================================

builder.Services
    .AddAuthentication(
        CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Pessoa/Login";
        options.AccessDeniedPath = "/Home/AcessoNegado";

        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;

        options.Events.OnValidatePrincipal = async context =>
        {
            var papeis = context.Principal!
                .FindAll(ClaimTypes.Role)
                .Select(claim => claim.Value switch
                {
                    "Administrador" => "A",
                    "Solicitante" => "S",
                    "Entregador" => "E",
                    _ => string.Empty
                })
                .ToArray();

            var pessoas = context.HttpContext
                .RequestServices
                .GetRequiredService<IPessoaService>();

            if (!uint.TryParse(
                    context.Principal.FindFirstValue(
                        ClaimTypes.NameIdentifier),
                    out var id)
                || !pessoas.SessaoValida(id, papeis))
            {
                context.RejectPrincipal();

                context.HttpContext.Session.Clear();

                await context.HttpContext.SignOutAsync(
                    context.Scheme.Name);
            }
        };
    });

// ==========================================
// 8. POLÍTICAS DE AUTORIZAÇÃO
// ==========================================

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Administrador", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireRole("Administrador");
    });
});

// ==========================================
// 9. CONSTRUIR A APLICAÇÃO
// ==========================================

var app = builder.Build();

// ==========================================
// 10. TRATAMENTO DE ERROS E HTTPS
// ==========================================

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// ==========================================
// 11. MIDDLEWARES
// ==========================================

app.UseRouting();

app.UseSession();

app.UseAuthentication();

app.UseAuthorization();

// ==========================================
// 12. ARQUIVOS ESTÁTICOS
// ==========================================

app.MapStaticAssets();

// ==========================================
// 13. CONFIGURAÇÃO DAS ROTAS MVC
// ==========================================

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// ==========================================
// 14. INICIAR A APLICAÇÃO
// ==========================================

app.Run();
