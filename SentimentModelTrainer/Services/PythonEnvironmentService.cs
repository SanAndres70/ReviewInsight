namespace SentimentModelTrainer.Services;

public sealed class PythonEnvironmentService
{
    public async Task<string> EnsureReadyAsync(string venvDir)
    {
        var pythonCheck = await ProcessRunner.RunAsync("python3", "--version");
        if (!pythonCheck.Success)
            throw new InvalidOperationException("Python3 не найден. Установите Python 3.8+.");

        Console.WriteLine($"Python: {pythonCheck.Output.Trim()}");

        EnsureVirtualEnvironmentExists(venvDir);

        var pythonExecutable = GetPythonExecutablePath(venvDir);
        Console.WriteLine("Проверка зависимостей Python...");

        var pipCheck = await ProcessRunner.RunAsync(
            pythonExecutable,
            "-c \"import transformers; import torch; import onnx; import onnxscript; print('OK')\"");

        if (pipCheck.Success && pipCheck.Output.Contains("OK"))
        {
            Console.WriteLine("Зависимости Python: OK");
            return pythonExecutable;
        }

        Console.WriteLine("Установка transformers и torch в локальный venv...");
        var installResult = await ProcessRunner.RunAsync(
            pythonExecutable,
            "-m pip install \"transformers>=4.40,<5\" \"torch>=2.0\" \"onnx>=1.16\" \"onnxscript>=0.1\" --quiet");

        if (!installResult.Success)
            throw new InvalidOperationException($"Не удалось установить Python-зависимости: {installResult.Error}");

        return pythonExecutable;
    }

    private static void EnsureVirtualEnvironmentExists(string venvDir)
    {
        if (Directory.Exists(venvDir))
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(venvDir)!);

        var result = ProcessRunner.RunAsync("python3", $"-m venv \"{venvDir}\"").GetAwaiter().GetResult();
        if (!result.Success)
            throw new InvalidOperationException($"Не удалось создать Python virtualenv: {result.Error}");
    }

    private static string GetPythonExecutablePath(string venvDir)
    {
        return Path.Combine(venvDir, "bin", "python");
    }
}
