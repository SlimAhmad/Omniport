// ----------------------------------------------------------------------------------
// Copyright (c) The Standard Organization: A coalition of the Good-Hearted Engineers
// ----------------------------------------------------------------------------------

using Omniport.Infrastructure.Services;

namespace Omniport.Infrastructure
{
    internal class Program
    {
        static void Main(string[] args)
        {
            var scriptGenerationService = new ScriptGenerationService();

            scriptGenerationService.GenerateBuildScript(branchName: "main");

            scriptGenerationService.GeneratePrLintScript(branchName: "main");
        }
    }
}
