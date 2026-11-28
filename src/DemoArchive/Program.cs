using FacebookArchive.Demo;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: DemoArchive <output folder>");
    return 2;
}
foreach (var file in MetaDownloadWriter.Write(args[0]))
{
    Console.WriteLine(file);
}
return 0;
