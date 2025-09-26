using System.Text.Json;
using System.Text.Json.Serialization;
using Amazon.Lambda.Core;
using Amazon.Lambda.SQSEvents;
using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using MongoDB.Driver;
using UpdateGameOwnersLambda.Entities;

[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace UpdateGameOwnersLambda;

public class Function
{
    private static readonly IMongoCollection<Game> _gamesCollection;
    private static readonly IAmazonSimpleNotificationService _snsClient;
    private static readonly string _gameEventsTopicArn;

    // Construtor estático para inicializar as conexões (executa uma vez por instância da Lambda)
    static Function()
    {
        // Configuração do MongoDB
        var connectionString = Environment.GetEnvironmentVariable("MONGODB_CONNECTION_STRING");
        var mongoClient = new MongoClient(connectionString);
        var database = mongoClient.GetDatabase("cloudgamesdb");
        _gamesCollection = database.GetCollection<Game>("games");
        // Configuração do SNS
        _snsClient = new AmazonSimpleNotificationServiceClient();
        _gameEventsTopicArn = Environment.GetEnvironmentVariable("GAME_EVENTS_TOPIC_ARN");
    }

    public async Task FunctionHandler(SQSEvent sqsEvent, ILambdaContext context)
    {
        foreach (var message in sqsEvent.Records)
        {
            await ProcessMessageAsync(message, context);
        }
    }

    private async Task ProcessMessageAsync(SQSEvent.SQSMessage message, ILambdaContext context)
    {
        try
        {
            context.Logger.LogInformation($"Processando mensagem de checkout: {message.Body}");
            var snsEnvelope = JsonSerializer.Deserialize<SnsEnvelope>(message.Body);
            var checkoutEvent = JsonSerializer.Deserialize<CheckoutEvent>(snsEnvelope.Message);

            if (checkoutEvent?.GameIds is null || !checkoutEvent.GameIds.Any())
            {
                context.Logger.LogWarning("Mensagem de checkout sem GameIds. Ignorando.");
                return;
            }

            // ETAPA 1: INCREMENTAR O CONTADOR NO MONGODB
            var filter = Builders<Game>.Filter.In(g => g.Id, checkoutEvent.GameIds);
            var update = Builders<Game>.Update.Inc(g => g.OwnershipCount, 1);
            await _gamesCollection.UpdateManyAsync(filter, update);
            context.Logger.LogInformation($"Contador de popularidade incrementado para {checkoutEvent.GameIds.Count} jogos.");

            // ETAPA 2: PUBLICAR OS JOGOS ATUALIZADOS PARA O INDEXADOR
            var updatedGames = await _gamesCollection.Find(filter).ToListAsync();

            var serializerOptions = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };

            foreach (var game in updatedGames)
            {
                var gameMessage = JsonSerializer.Serialize(game, serializerOptions);
                var publishRequest = new PublishRequest
                {
                    TopicArn = _gameEventsTopicArn,
                    Message = gameMessage
                };
                await _snsClient.PublishAsync(publishRequest);
            }
            context.Logger.LogInformation($"{updatedGames.Count} jogos atualizados foram republicados para o tópico de eventos.");
        }
        catch (Exception ex)
        {
            context.Logger.LogError(ex, "Erro ao processar evento de popularidade.");
            throw;
        }
    }
}

public class CheckoutEvent { public List<Guid> GameIds { get; set; } }
public class SnsEnvelope { public string Message { get; set; } }