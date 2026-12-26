
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace Dominara.Services
{
    public class GroqAiService
    {
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;

        // Groq's chat completion endpoint.
        private const string ApiEndpoint =
            "https://api.groq.com/openai/v1/chat/completions";

        // The AI model used by Dominara.
        private const string Model =
            "openai/gpt-oss-20b";

        // Receives HttpClient and reads the API key from User Secrets.
        public GroqAiService(
            HttpClient httpClient,
            IConfiguration configuration)
        {
            _httpClient = httpClient;

            _apiKey = configuration["Groq:ApiKey"]
                ?? throw new InvalidOperationException(
                    "Groq API key is missing from configuration.");
        }

        // Sends a simple test message to verify the Groq connection.
        public async Task<string> TestConnectionAsync(
            CancellationToken cancellationToken = default)
        {
            // Prepare a simple conversation for the AI model.
            var requestBody = new
            {
                model = Model,

                messages = new[]
                {
                    new
                    {
                        role = "system",
                        content = "You are the AI assistant for Dominara."
                    },
                    new
                    {
                        role = "user",
                        content =
                            "Reply with exactly: Dominara AI connection successful."
                    }
                },

                max_completion_tokens = 256
            };

            // Create the HTTP request.
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                ApiEndpoint);

            // Authenticate the request using the Groq API key.
            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", _apiKey);

            // Convert the request information into JSON.
            request.Content = JsonContent.Create(requestBody);

            // Send the request to Groq.
            using var response = await _httpClient.SendAsync(
                request,
                cancellationToken);

            // Read the response returned by Groq.
            string responseBody =
                await response.Content.ReadAsStringAsync(
                    cancellationToken);

            // Report API errors without exposing the API key.
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"Groq API request failed. " +
                    $"Status: {(int)response.StatusCode} " +
                    $"{response.StatusCode}. " +
                    $"Details: {responseBody}");
            }

            // Read the AI-generated message from the JSON response.
            using var json = JsonDocument.Parse(responseBody);

            string? aiMessage = json.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            if (string.IsNullOrWhiteSpace(aiMessage))
            {
                throw new InvalidOperationException(
                    "Groq returned an empty AI response.");
            }

            return aiMessage.Trim();
        }

        // Sends a request to Groq and requires a response
        // that follows the supplied JSON Schema.
        public async Task<string> GetStructuredResponseAsync(
            string systemPrompt,
            string userPrompt,
            string schemaName,
            object jsonSchema,
            CancellationToken cancellationToken = default)
        {
            // Validate the information required for the AI request.
            if (string.IsNullOrWhiteSpace(systemPrompt))
            {
                throw new ArgumentException(
                    "A system prompt is required.",
                    nameof(systemPrompt));
            }

            if (string.IsNullOrWhiteSpace(userPrompt))
            {
                throw new ArgumentException(
                    "A user prompt is required.",
                    nameof(userPrompt));
            }

            if (string.IsNullOrWhiteSpace(schemaName))
            {
                throw new ArgumentException(
                    "A schema name is required.",
                    nameof(schemaName));
            }

            ArgumentNullException.ThrowIfNull(jsonSchema);

            // Prepare a request containing the instructions and game information.
            var requestBody = new
            {
                model = Model,

                messages = new[]
                {
                    new
                    {
                        role = "system",
                        content = systemPrompt
                    },
                    new
                    {
                        role = "user",
                        content = userPrompt
                    }
                },

                // Allow sufficient space for the structured AI response.
                max_completion_tokens = 1024,

                // Use less reasoning to reduce unnecessary token consumption.
                reasoning_effort = "low",

                // Require the AI response to follow our JSON Schema.
                response_format = new
                {
                    type = "json_schema",

                    json_schema = new
                    {
                        name = schemaName,
                        strict = true,
                        schema = jsonSchema
                    }
                }
            };

            // Store the response returned by Groq.
            string responseBody = string.Empty;

            // Allow up to three attempts when temporary rate limits occur.
            const int maximumAttempts = 3;

            for (int attempt = 1; attempt <= maximumAttempts; attempt++)
            {
                // Create a fresh HTTP request for each attempt.
                using var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    ApiEndpoint);

                // Authenticate using the API key stored in User Secrets.
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", _apiKey);

                // Convert the request body into JSON.
                request.Content = JsonContent.Create(requestBody);

                // Send the request to Groq.
                using var response = await _httpClient.SendAsync(
                    request,
                    cancellationToken);

                // Read the response body.
                responseBody = await response.Content.ReadAsStringAsync(
                    cancellationToken);

                // Check whether Groq temporarily rejected the request.
                if (response.StatusCode == HttpStatusCode.TooManyRequests &&
                    attempt < maximumAttempts)
                {
                    // Use Groq's recommended retry delay when available.
                    TimeSpan retryDelay =
                        response.Headers.RetryAfter?.Delta
                        ?? TimeSpan.FromSeconds(8);

                    // Check whether Groq supplied a specific retry date.
                    if (response.Headers.RetryAfter?.Date is DateTimeOffset retryDate)
                    {
                        retryDelay = retryDate - DateTimeOffset.UtcNow;
                    }

                    // Ensure the delay is positive.
                    if (retryDelay < TimeSpan.Zero)
                    {
                        retryDelay = TimeSpan.FromSeconds(8);
                    }

                    // Add one extra second to avoid retrying too early.
                    retryDelay += TimeSpan.FromSeconds(1);

                    // Wait before making another request.
                    await Task.Delay(retryDelay, cancellationToken);

                    continue;
                }

                // Report unsuccessful API responses.
                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException(
                        $"Groq API request failed. " +
                        $"Status: {(int)response.StatusCode} " +
                        $"{response.StatusCode}. " +
                        $"Details: {responseBody}");
                }

                // The request succeeded, so no additional attempt is necessary.
                break;
            }

            // Extract the model's generated message.
            using var json = JsonDocument.Parse(responseBody);

            string? aiMessage = json.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            if (string.IsNullOrWhiteSpace(aiMessage))
            {
                throw new InvalidOperationException(
                    "Groq returned an empty structured response.");
            }

            return aiMessage.Trim();
        }
    }
}

