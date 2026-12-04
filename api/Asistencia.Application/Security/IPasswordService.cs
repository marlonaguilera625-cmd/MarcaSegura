namespace Asistencia.Application.Security;

public interface IPasswordService
{
    string Hash(string password);
    PasswordCheck Verify(string password, string hash);
}

public enum PasswordCheck
{
    Failed,
    Success,
    NeedsRehash
}
