using Microsoft.Identity.Client;
using Microsoft.Identity.Web;
using Newtonsoft.Json;
using System.Net.Http.Headers;
using System.Text;
using VollMed.Web.Interfaces;

namespace VollMed.Web.Services
{
    delegate Task<HttpResponseMessage> HttpVerbMethodUri(Uri requestUri, HttpContent content);
    delegate Task<HttpResponseMessage> HttpVerbMethodString(string requestUri, HttpContent content);

    public abstract class BaseHttpService(IConfiguration configuration, IHttpClientFactory httpClientFactory, ILogger<BaseHttpService> logger, ITokenAcquisition tokenAcquisition) : IService, IBaseHttpService
    {
        protected readonly IConfiguration _configuration = configuration;
        protected readonly IHttpClientFactory _httpClientFactory = httpClientFactory;
        protected readonly ILogger<BaseHttpService> _logger = logger;
        private readonly ITokenAcquisition _tokenAcquisition = tokenAcquisition;
        protected HttpContext _httpContext = null;

        public abstract string Scope { get; }

        protected async Task<T> GetAsync<T>(string uri, params object[] param)
        {
            var requestUri = string.Format(uri, param);

            foreach (var par in param)
            {
                requestUri += string.Format($"/{par}");
            }

            using HttpClient httpClient = await GetHttpClientAsync();
            
            string json;

            try
            {
                json = await httpClient.GetStringAsync(requestUri);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error calling Web API");
                throw;
            }

            return JsonConvert.DeserializeObject<T>(json);
        }

        protected async Task<T> PutOrPostAsync<T>(string uri, object content)
        {
            using HttpClient httpClient = await GetHttpClientAsync();

            var httpVerbMethod = new HttpVerbMethodString(httpClient.PutAsync);
            return await PutOrPostAsync<T>(uri, content, httpVerbMethod);
        }

        protected async Task DeleteAsync<T>(string uri, params object[] param)
        {
            var requestUri = string.Format(uri, param);

            foreach (var par in param)
            {
                requestUri += string.Format($"/{par}");
            }

            using HttpClient httpClient = await GetHttpClientAsync();

            var json = await httpClient.DeleteAsync(requestUri);
        }

        private async Task<T> PutOrPostAsync<T>(string uri, object content, HttpVerbMethodString httpVerbMethod)
        {
            var jsonIn = JsonConvert.SerializeObject(content);
            var stringContent = new StringContent(jsonIn, Encoding.UTF8, "application/json");

            HttpResponseMessage httpResponse = await httpVerbMethod(uri, stringContent);
            if (!httpResponse.IsSuccessStatusCode)
            {
                var errorContent = await httpResponse.Content.ReadAsStringAsync();
                throw new HttpRequestException(errorContent);
            }
            var jsonOut = await httpResponse.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<T>(jsonOut);
        }

        private async Task<HttpClient> GetHttpClientAsync()
        {
            HttpClient httpClient = _httpClientFactory.CreateClient(_configuration["VollMed_WebApi:Name"] ?? "");
            await SetTokenAsync(httpClient);
            return httpClient;
        }

        private async Task SetTokenAsync(HttpClient httpClient)
        {
            string[] scopes = [_configuration["VollMed_WebApi:Scope"]!];

            try
            {
                // Tenta pegar o token silenciosamente (AcquireTokenSilent)
                var accessToken = await _tokenAcquisition.GetAccessTokenForUserAsync(scopes);
                httpClient.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", accessToken);
            }
            catch (MsalUiRequiredException)
            {
                // Se não conseguir de forma silenciosa, redireciona para login
                // (em API pode lançar para o middleware de autenticação tratar)
                throw;
            }
        }
    }
}

