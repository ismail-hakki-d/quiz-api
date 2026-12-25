namespace QuizPulse.Api.Services.Sessions;

public interface IJoinCodeGenerator
{
    string Generate(int length = JoinCodeGenerator.DefaultLength);
}
