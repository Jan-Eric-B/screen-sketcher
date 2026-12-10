namespace ScreenSketcher.Services
{
    /// <summary>
    /// Outcome of a save attempt
    /// </summary>
    internal abstract record SaveResult
    {
        private SaveResult() { }

        public sealed record Saved(string Path) : SaveResult;

        public sealed record Cancelled : SaveResult;

        public sealed record Failed(Exception Error) : SaveResult;
    }
}
