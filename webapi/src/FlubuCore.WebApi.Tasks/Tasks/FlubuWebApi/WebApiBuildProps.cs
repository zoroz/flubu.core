namespace FlubuCore.Tasks.FlubuWebApi
{
    /// <summary>
    /// Build properties the web api tasks share.
    /// </summary>
    internal static class WebApiBuildProps
    {
        /// <summary>
        /// Web api url <see cref="GetTokenTask"/> got the token from; the other web api tasks use the same server.
        /// </summary>
        internal const string LastWebApiBaseUrl = "LastWebApiBaseUrl";
    }
}
