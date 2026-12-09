
using Core;
using Microsoft.AspNetCore.Authentication;
using System.Security.Claims;
using Core.Service;
using Service;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<BiPiEntregasContext>(options =>
    options.UseMySQL(
        builder.Configuration.GetConnectionString("BiPiEntregas")
        ?? throw new InvalidOperationException(
            "A conexão BiPiEntregas não foi configurada.")));


builder.Services.AddTransient<IPessoaService, PessoaService>();
builder.Services.AddTransient<ISolicitacaoEntregaService, SolicitacaoEntregaService>();
builder.Services.AddTransient<IPagamentoService, PagamentoService>();
builder.Services.AddTransient<IRepasseService, RepasseService>();

builder.Services.AddAutoMapper(cfg => { }, typeof(Program).Assembly);

builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession();

// Autenticação por cookie
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Pessoa/Login";
        options.AccessDeniedPath = "/Home/AcessoNegado";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Events.OnValidatePrincipal = async context =>
        {
            var papeis = context.Principal!.FindAll(ClaimTypes.Role)
                .Select(claim => claim.Value switch
                {
                    "Administrador" => "A",
                    "Solicitante" => "S",
                    "Entregador" => "E",
                    _ => string.Empty
                }).ToArray();
            var pessoas = context.HttpContext.RequestServices.GetRequiredService<IPessoaService>();
            if (!uint.TryParse(context.Principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
                !pessoas.SessaoValida(id, papeis))
            {
                context.RejectPrincipal();
                context.HttpContext.Session.Clear();
                await context.HttpContext.SignOutAsync(context.Scheme.Name);
            }
        };
    });

// Políticas de autorização
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Administrador", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireRole("Administrador");
    });
});

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
