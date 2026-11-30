using PositiveRate.Publish;
using PositiveRate.Server;

// The lines every school speaks are the server's, and this is where they are handed to the publishing pipeline.
using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, pressed) =>
{
    pressed.Cancel = true;
    stop.Cancel();
};

var tool = new PublishTool(Console.Out, Console.Error, EngineLines.All, options => new PiperSpeaker(options));
return await tool.RunAsync(args, Directory.GetCurrentDirectory(), stop.Token);
