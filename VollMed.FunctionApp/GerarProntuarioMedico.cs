using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Text.Json;


namespace VollMed.FunctionApp;

public class GerarProntuarioMedico
{
    private readonly ILogger<GerarProntuarioMedico> _logger;
    private readonly string _sqlConnectionString;
    private readonly string _redisConnectionString;
    private readonly IConnectionMultiplexer _redis;

    public GerarProntuarioMedico(ILogger<GerarProntuarioMedico> logger, IConnectionMultiplexer redis)
    {
        _logger = logger;
        _sqlConnectionString = Environment.GetEnvironmentVariable("SqlConnectionString")!;
        _redisConnectionString = Environment.GetEnvironmentVariable("RedisConnectionString")!;
        _redis = redis;
    }

    private const string TemplateProntuario = @"
        # Prontuário Médico

        Data do Atendimento: {0:dd/MM/yyyy HH:mm}

        ## 1. Identificação do médico
        Nome médico: {1}
        CRM: {2}
        Especialidade: {3}

        ## 2. Identificação do Paciente
        CPF: {4}
        Nome Completo:
        Data de Nascimento:

        ## 3. Anamnese
        Queixa Principal:
        Medicação em uso:
    ";

    //[Function("RedisTest")]
    //public async Task Run(
    //    [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "redis-test")] HttpRequest req,
    //    FunctionContext context)
    //{
    //    var logger = context.GetLogger("RedisTest");

    //    var database = _redis.GetDatabase();

    //    await database.StringSetAsync(
    //        "test-key",
    //        "Hello Azure Managed Redis!"
    //    );

    //    var result = await database.StringGetAsync("test-key");

    //    logger.LogInformation("Redis result: {Result}", result);
    //}

    [Function("GerarProntuarioMedico")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "prontuario/{id:long}")] HttpRequest req, long id)
    {
        _logger.LogInformation("C# HTTP trigger function processed a request.");

        try
        {
            var stopwatch = new Stopwatch();
            stopwatch.Start();

            // 1. Tenta obter o prontuário do cache Redis
            var db = _redis.GetDatabase();
            var prontuarioJson = await db.StringGetAsync($"consulta:{id}");
            Prontuario? prontuario = null;

            if (!prontuarioJson.IsNullOrEmpty)
            {
                _logger.LogInformation("Dados encontrados no cache.");
                prontuario = JsonSerializer.Deserialize<Prontuario>((string)prontuarioJson!);
            }
            else
            {
                _logger.LogInformation("Dados não encontrados no cache. Consultando o banco SQL.");
                using (var conn = new SqlConnection(_sqlConnectionString))
                {
                    await conn.OpenAsync();
                    var cmd = new SqlCommand("SELECT m.Id, m.Nome, m.Crm, m.Especialidade, c.Data, c.Paciente FROM Medicos m INNER JOIN Consultas c ON m.Id = c.MedicoId WHERE c.Id = @Id", conn);
                    cmd.Parameters.AddWithValue("@Id", id);

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            prontuario = new Prontuario
                            {
                                MedicoId = reader.GetInt64(0),
                                MedicoNome = reader.GetString(1),
                                MedicoCrm = reader.GetString(2),
                                MedicoEspecialidade = reader.GetInt32(3),
                                ConsultaData = reader.GetDateTime(4),
                                ConsultaPaciente = reader.GetString(5)
                            };

                            // 2. Salva no cache Redis por 1 hora
                            await db.StringSetAsync(
                                $"consulta:{id}",
                                JsonSerializer.Serialize(prontuario),
                                TimeSpan.FromHours(1));

                            _logger.LogInformation("Dados do prontuário salvos no cache Redis.");
                        }
                        else
                        {
                            prontuario = null;
                        }
                    }
                }
            }

            stopwatch.Stop();
            _logger.LogInformation($"Tempo de execução (ms): {stopwatch.ElapsedMilliseconds}");

            if (prontuario == null)
            {
                return new NotFoundObjectResult($"Consulta com Id {id} não encontrada.");
            }

            // 2. Montar template do prontuário
            _logger.LogInformation("Prontuário médico gerado:");
            _logger.LogInformation(TemplateProntuario
                , prontuario.ConsultaData
                , prontuario.MedicoNome
                , prontuario.MedicoCrm
                , Enum.GetName(typeof(Especialidade), prontuario.MedicoEspecialidade)
                , prontuario.ConsultaPaciente);

            return new OkObjectResult($"Prontuário do médico {prontuario.MedicoNome} gerado com sucesso!");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex.Message);
            _logger.LogError(ex.ToString());
            _logger.LogError(ex, "Erro ao gerar prontuário médico...");
            return new StatusCodeResult(StatusCodes.Status500InternalServerError);
        }
    }

}

public class Prontuario
{
    public long MedicoId { get; set; }
    public string MedicoNome { get; set; } = string.Empty;
    public string MedicoCrm { get; set; } = string.Empty;
    public int MedicoEspecialidade { get; set; }
    public DateTime ConsultaData { get; set; }
    public string ConsultaPaciente { get; set; } = string.Empty;
}

public enum Especialidade
{
    [Display(Name = "Cardiologia")] Cardiologia = 1,
    [Display(Name = "Neurocirurgia")] Neurocirurgia = 2,
    [Display(Name = "Cirurgia Geral")] CirurgiaGeral = 3,
    [Display(Name = "Pediatria")] Pediatria = 4,
    [Display(Name = "Oncologia")] Oncologia = 5,
    [Display(Name = "Diagnóstico")] Diagnostico = 6
}