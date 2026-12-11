using System;

public abstract class BaseApi {
    private const string PRODUCTION_URL = "https://farmplease-server.onrender.com/api";
    private static string _baseUrl;

    /// <summary>The server API root. A "-server http://127.0.0.1:3000/api" command line argument points the game at a local server.</summary>
    protected static string BaseUrl => _baseUrl ??= ReadBaseUrl();

    private static string ReadBaseUrl() {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) {
            if (args[i] == "-server") {
                return args[i + 1].TrimEnd('/');
            }
        }

        return PRODUCTION_URL;
    }
}

[Serializable]
public class AbstractMongoEntity {
    public string _id;
    public string createdAt;
    public string updatedAt;
    public string __v;

    public DateTime CreatedAt => DateTime.Parse(createdAt);
    public DateTime UpdatedAt => DateTime.Parse(updatedAt);
}