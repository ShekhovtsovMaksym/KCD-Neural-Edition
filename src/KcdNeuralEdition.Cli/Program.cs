using System.Text;
using KcdNeuralEdition.Cli;

try
{
    Console.OutputEncoding = new UTF8Encoding(false);
    Console.InputEncoding = new UTF8Encoding(false);
}
catch { }

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

var exitCode = await CliRunner.RunAsync(args, Console.Out, Console.Error, engine: null, ct: cts.Token).ConfigureAwait(false);
return exitCode;
