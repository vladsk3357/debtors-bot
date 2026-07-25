namespace DebtorsBot.Application.Localization;

public interface IBotLocalizer
{
    string Get(string key, string? language, params object[] args);
}
