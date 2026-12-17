using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BvTrayWeather;

public class City { public string Name { get; set; } public double Latitude { get; set; } public double Longitude { get; set; } }
public class Entry { public string Label { get; set; } public string Value { get; set; } public string Icon { get; set; } public string Extra { get; set; } }
public record Report(string Icon, string Temp, string Condition, string Feels, List<Entry> Details, List<Entry> Hours, List<Entry> Days, List<double> Temps, List<double> Rain);

public class Settings
{
    public string City { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public bool Fahrenheit { get; set; }
    public int Theme { get; set; }
    public int Wind { get; set; }
    public bool TrayShowsIcon { get; set; }
    public int Minutes { get; set; } = 15;

    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "bvTrayWeather", "settings.json");
    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)); }
        catch { return new Settings(); }
    }
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
    }
}

public static class Weather
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    static readonly CultureInfo Br = new("pt-BR");
    static async Task<JsonNode> Json(string url) => JsonNode.Parse(await Http.GetStringAsync(url));
    static string N(double value) => value.ToString(CultureInfo.InvariantCulture);
    static double D(JsonNode node) => node?.GetValue<double>() ?? 0;
    static string Deg(JsonNode node) => $"{Math.Round(D(node))}°";

    static (string, string) Describe(int code, bool day = true) => code switch
    {
        0 => (day ? "☀️" : "🌙", "Céu limpo"),
        1 or 2 => (day ? "🌤️" : "☁️", "Parcialmente nublado"),
        3 => ("☁️", "Nublado"),
        45 or 48 => ("🌫️", "Neblina"),
        >= 51 and <= 57 => ("🌦️", "Garoa"),
        >= 61 and <= 67 or >= 80 and <= 82 => ("🌧️", "Chuva"),
        >= 71 and <= 77 or 85 or 86 => ("🌨️", "Neve"),
        >= 95 => ("⛈️", "Tempestade"),
        _ => ("🌡️", "Indefinido"),
    };

    // Approximate location from the public IP address.
    public static async Task<City> Locate()
    {
        var r = await Json("https://ipwho.is/");
        if (r["success"]?.GetValue<bool>() != true) throw new Exception("Não foi possível detectar a localização.");
        return new City { Name = $"{(string)r["city"]}, {(string)r["country"]}", Latitude = D(r["latitude"]), Longitude = D(r["longitude"]) };
    }

    public static async Task<List<City>> Search(string name)
    {
        var json = await Json($"https://geocoding-api.open-meteo.com/v1/search?count=8&language=pt&name={Uri.EscapeDataString(name)}");
        return json["results"]?.AsArray().Select(r => new City
        {
            Name = string.Join(", ", new[] { (string)r["name"], (string)r["admin1"], (string)r["country"] }.Where(x => x != null)),
            Latitude = D(r["latitude"]), Longitude = D(r["longitude"]),
        }).ToList() ?? new();
    }

    public static async Task<Report> Get(Settings s)
    {
        var at = $"latitude={N(s.Latitude)}&longitude={N(s.Longitude)}&timezone=auto";
        var json = await Json("https://api.open-meteo.com/v1/forecast?" + at +
            "&current=temperature_2m,apparent_temperature,relative_humidity_2m,surface_pressure,wind_speed_10m,weather_code,is_day" +
            "&hourly=temperature_2m,weather_code,precipitation_probability,is_day" +
            "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,uv_index_max,sunrise,sunset" +
            (s.Fahrenheit ? "&temperature_unit=fahrenheit" : "") +
            "&wind_speed_unit=" + new[] { "kmh", "ms", "mph" }[s.Wind]);
        string air = "—";
        var pollutants = new List<Entry>();
        try
        {
            var aq = await Json("https://air-quality-api.open-meteo.com/v1/air-quality?current=european_aqi,pm10,pm2_5,nitrogen_dioxide,ozone,sulphur_dioxide,carbon_monoxide&" + at);
            var v = D(aq["current"]["european_aqi"]);
            air = v <= 20 ? "Boa" : v <= 40 ? "Razoável" : v <= 60 ? "Moderada" : v <= 80 ? "Ruim" : "Muito ruim";
            foreach (var (key, label) in new[] { ("pm2_5", "PM2,5"), ("pm10", "PM10"), ("nitrogen_dioxide", "NO₂"), ("ozone", "Ozônio"), ("sulphur_dioxide", "SO₂"), ("carbon_monoxide", "CO") })
                pollutants.Add(new Entry { Label = label, Value = $"{Math.Round(D(aq["current"][key]))} µg/m³" });
        }
        catch { /* air quality is optional */ }

        var now = json["current"]; var h = json["hourly"]; var d = json["daily"];
        var (icon, text) = Describe((int)D(now["weather_code"]), D(now["is_day"]) == 1);
        var details = new (string, string)[]
        {
            ("Umidade", $"{D(now["relative_humidity_2m"])}%"),
            ("Vento", $"{Math.Round(D(now["wind_speed_10m"]))} {new[] { "km/h", "m/s", "mph" }[s.Wind]}"),
            ("Pressão", $"{Math.Round(D(now["surface_pressure"]))} hPa"),
            ("Qualidade do ar", air),
            ("Índice UV máx.", $"{Math.Round(D(d["uv_index_max"][0]))}"),
            ("Nascer do sol", ((string)d["sunrise"][0])[11..]),
            ("Pôr do sol", ((string)d["sunset"][0])[11..]),
        }.Select(x => new Entry { Label = x.Item1, Value = x.Item2 }).ToList();
        details.AddRange(pollutants);

        var hour = ((string)now["time"])[..13];
        var times = h["time"].AsArray().Select(t => (string)t).ToList();
        var start = Math.Max(0, times.FindIndex(t => t.StartsWith(hour)));
        var hours = Enumerable.Range(start, Math.Min(24, times.Count - start)).Select(i => new Entry
        {
            Label = times[i][11..], Value = Deg(h["temperature_2m"][i]),
            Icon = Describe((int)D(h["weather_code"][i]), D(h["is_day"][i]) == 1).Item1,
            Extra = $"💧{D(h["precipitation_probability"][i])}%",
        }).ToList();

        var days = d["time"].AsArray().Select((t, i) => new Entry
        {
            Label = i == 0 ? "Hoje" : DateTime.Parse((string)t, CultureInfo.InvariantCulture).ToString("ddd dd/MM", Br),
            Icon = Describe((int)D(d["weather_code"][i])).Item1,
            Extra = $"Chuva {D(d["precipitation_probability_max"][i])}%   ·   UV {Math.Round(D(d["uv_index_max"][i]))}",
            Value = $"{Deg(d["temperature_2m_min"][i])}  /  {Deg(d["temperature_2m_max"][i])}",
        }).ToList();

        var unit = s.Fahrenheit ? "F" : "C";
        return new Report(icon, Deg(now["temperature_2m"]) + unit, text, "Sensação de " + Deg(now["apparent_temperature"]), details, hours, days,
            Enumerable.Range(start, hours.Count).Select(i => D(h["temperature_2m"][i])).ToList(),
            Enumerable.Range(start, hours.Count).Select(i => D(h["precipitation_probability"][i])).ToList());
    }
}
