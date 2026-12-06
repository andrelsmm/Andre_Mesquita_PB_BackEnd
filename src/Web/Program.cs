using System.Text.Json.Serialization;
using Interfaces;
using Repositories;
using Services;
using Web;

var builder = WebApplication.CreateBuilder(args);

// Raiz de composição: só aqui as implementações são escolhidas.
var pastas = PastaDados.Resolver(builder.Configuration, builder.Environment.ContentRootPath);
var bancoNovo = PreparadorBanco.Preparar(pastas.Dados, pastas.Banco);
var contexto = new ContextoDadosCsv(pastas.Banco);

builder.Services.AddSingleton(pastas);
builder.Services.AddSingleton<IContextoDados>(contexto);
builder.Services.AddSingleton<IRelogio, RelogioSistema>();
builder.Services.AddSingleton(new OpcoesAplicacao());
builder.Services.AddSingleton<ImportadorCsv>();
builder.Services.AddSingleton<IServicoColeta, ServicoColeta>();
builder.Services.AddSingleton<IServicoParadas, ServicoParadas>();
builder.Services.AddSingleton<IServicoOrdens, ServicoOrdens>();
builder.Services.AddSingleton<IServicoConciliacao, ServicoConciliacao>();
builder.Services.AddSingleton<IServicoIndicadores, ServicoIndicadores>();
builder.Services.AddSingleton<IServicoMonitoramento, ServicoMonitoramento>();
builder.Services.AddSingleton<IServicoManutencao, ServicoManutencao>();
builder.Services.AddSingleton<IServicoCorrecoes, ServicoCorrecoes>();
builder.Services.AddSingleton<IServicoQualidade, ServicoQualidade>();
builder.Services.AddSingleton<IServicoAnalise, ServicoAnalise>();
builder.Services.AddSingleton<IServicoCadastros, ServicoCadastros>();
builder.Services.AddSingleton<IServicoRelatorios, ServicoRelatorios>();

builder.Services.AddRazorPages();
builder.Services.AddControllers(o => o.Filters.Add<FiltroDeErros>())
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

// Banco recém-criado a partir dos exemplos: deriva a linha do tempo de cada máquina a partir dos eventos.
if (bancoNovo || (!contexto.Periodos.Any() && contexto.Eventos.Any()))
    Demonstracao.Preparar(app.Services, app.Logger);

// Os serviços fazem ler-e-gravar sobre os mesmos arquivos: as requisições que escrevem são serializadas.
var trava = new SemaphoreSlim(1, 1);
app.Use(async (http, next) =>
{
    if (HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method)) { await next(); return; }
    await trava.WaitAsync();
    try { await next(); }
    finally { trava.Release(); }
});

app.UseStaticFiles();
app.UseRouting();
app.MapRazorPages();
app.MapControllers();
app.Run();
