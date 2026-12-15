using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PennyPet
{
    internal sealed class OpenMeteoGeocodingClient
    {
        internal const string Endpoint =
            "https://geocoding-api.open-meteo.com/v1/search";
        private const int DisplayResultCount = 5;
        private const int PinyinCandidateCount = 20;
        private readonly HttpClient _httpClient;

        internal OpenMeteoGeocodingClient(HttpClient httpClient)
        {
            _httpClient = httpClient ??
                throw new ArgumentNullException(nameof(httpClient));
        }

        internal async Task<IReadOnlyList<WeatherLocation>> SearchAsync(
            string query)
        {
            return await SearchAsync(query, CancellationToken.None)
                .ConfigureAwait(false);
        }

        internal async Task<IReadOnlyList<WeatherLocation>> SearchAsync(
            string query, CancellationToken cancellationToken)
        {
            Uri uri = BuildUri(query);
            using (HttpResponseMessage response = await _httpClient.GetAsync(
                uri, HttpCompletionOption.ResponseContentRead,
                cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                string json = await response.Content.ReadAsStringAsync()
                    .ConfigureAwait(false);
                string city = WeatherCityPinyin.CityName(query);
                return ParseResults(json,
                    WeatherCityPinyin.ContainsHan(city) ? city : null);
            }
        }

        private static IReadOnlyList<WeatherLocation> ParseResults(
            string json, string chineseCity)
        {
            GeocodingResponse response = new JavaScriptSerializer()
                .Deserialize<GeocodingResponse>(json);
            List<WeatherLocation> results = new List<WeatherLocation>();
            if (response == null || response.results == null) return results;
            foreach (GeocodingResult item in response.results)
            {
                WeatherLocation location;
                if (item != null && WeatherLocation.TryCreate(
                    chineseCity == null ? item.name : LocalizedCityName(item),
                    item.admin1, item.country, item.latitude, item.longitude,
                    item.timezone, out location))
                    results.Add(location);
            }
            if (chineseCity == null) return results;

            string requestedName = WeatherCityPinyin.WithoutCitySuffix(chineseCity);
            string requestedPinyin = WeatherCityPinyin.PinyinKey(requestedName);
            return results.OrderBy(location =>
                WeatherCityPinyin.WithoutCitySuffix(location.Name) == requestedName
                    ? 0 : WeatherCityPinyin.PinyinKey(location.Name) == requestedPinyin
                        ? 1 : 2)
                .Take(DisplayResultCount).ToList();
        }

        private static string LocalizedCityName(GeocodingResult item)
        {
            // Some city centers, such as Yichun in Jiangxi, only have a
            // Chinese label in the administrative area returned by Open-Meteo.
            if (String.IsNullOrWhiteSpace(item.name) ||
                WeatherCityPinyin.ContainsHan(item.name) ||
                !WeatherCityPinyin.ContainsHan(item.admin2) ||
                (item.feature_code != "PPLA" && item.feature_code != "PPLA2" &&
                 item.feature_code != "PPLA3"))
                return item.name;

            string romanizedName = WeatherCityPinyin.PinyinKey(item.name);
            return romanizedName.Length > 0 &&
                romanizedName == WeatherCityPinyin.PinyinKey(item.admin2)
                ? item.admin2 : item.name;
        }

        internal static Uri BuildUri(string query)
        {
            string normalized = (query ?? String.Empty).Trim();
            if (normalized.Length < 2)
                throw new ArgumentException("City query is too short.",
                    nameof(query));
            int count = WeatherCityPinyin.ContainsHan(WeatherCityPinyin.CityName(normalized))
                ? PinyinCandidateCount : DisplayResultCount;
            return new Uri(Endpoint + "?name=" +
                Uri.EscapeDataString(WeatherCityPinyin.ToSearchQuery(normalized)) +
                "&count=" + count + "&language=zh&format=json");
        }

        // JavaScriptSerializer binds these property names to the wire JSON.
        [Obfuscation(Exclude = false, Feature = "-rename", ApplyToMembers = true)]
        private sealed class GeocodingResponse
        {
            public GeocodingResult[] results { get; set; }
        }

        [Obfuscation(Exclude = false, Feature = "-rename", ApplyToMembers = true)]
        private sealed class GeocodingResult
        {
            public string name { get; set; }
            public string admin1 { get; set; }
            public string admin2 { get; set; }
            public string feature_code { get; set; }
            public string country { get; set; }
            public double latitude { get; set; }
            public double longitude { get; set; }
            public string timezone { get; set; }
        }
    }
}
