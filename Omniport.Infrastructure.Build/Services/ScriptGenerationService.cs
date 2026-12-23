// ----------------------------------------------------------------------------------
// Copyright (c) The Standard Organization: A coalition of the Good-Hearted Engineers
// ----------------------------------------------------------------------------------

using ADotNet.Clients;
using ADotNet.Models.Pipelines.GithubPipelines.DotNets;
using ADotNet.Models.Pipelines.GithubPipelines.DotNets.Tasks;
using ADotNet.Models.Pipelines.GithubPipelines.DotNets.Tasks.SetupDotNetTaskV5s;
using Omniport.Infrastructure.Models;

namespace Omniport.Infrastructure.Services
{
    internal class ScriptGenerationService
    {
        private const string DotNetVersion = "11.0.x";
        private readonly ADotNetClient adotNetClient;

        public ScriptGenerationService() =>
            adotNetClient = new ADotNetClient();

        // Every push and pull request builds and tests. Merging a pull request titled "RELEASES: ..."
        // also tags the version in Omniport.csproj and publishes the packages to NuGet.
        public void GenerateBuildScript(string branchName)
        {
            const string buildJobName = "build";
            const string acceptanceJobName = "build-integration";
            const string tagJobName = "add_tag";

            var githubPipeline = new GithubPipeline
            {
                Name = "Build, Test And Publish",

                OnEvents = new Events
                {
                    Push = new PushEvent { Branches = [branchName] },

                    PullRequest = new PullRequestEvent
                    {
                        Types = ["opened", "synchronize", "reopened", "closed"],
                        Branches = [branchName]
                    }
                },

                Jobs = new Dictionary<string, Job>
                {
                    { buildJobName, CreateBuildJob() },
                    { acceptanceJobName, CreateAcceptanceJob() },
                    { tagJobName, CreateTagJob(buildJobName, acceptanceJobName, branchName) },
                    { "publish", CreatePublishJob(tagJobName) }
                }
            };

            WriteScript(githubPipeline, fileName: "build.yml");
        }

        private static Job CreateBuildJob() =>
            CreateTestJob(
                name: "Build & Unit Tests",
                testCommand: "dotnet test Omniport.Tests.Unit --no-build --verbosity normal");

        // One run per database. The tests start their own database container.
        private static Job CreateAcceptanceJob()
        {
            Job acceptanceJob = CreateTestJob(
                name: "Build & Acceptance Tests",
                testCommand: "dotnet test Omniport.Tests.Acceptance --no-build --verbosity normal "
                    + "--filter \"FullyQualifiedName~.${{ matrix.provider }}StorageBrokerProviderTests\"");

            acceptanceJob.Strategy = new MatrixStrategy
            {
                FailFast = false,

                Matrix = new Dictionary<string, List<string>>
                {
                    { "provider", ["SqlServer", "PostgreSql", "PostgreSql18"] }
                }
            };

            return acceptanceJob;
        }

        private static Job CreateTestJob(string name, string testCommand) =>
            new()
            {
                Name = name,
                RunsOn = BuildMachines.UbuntuLatest,

                Steps =
                [
                    new CheckoutTaskV5 { Name = "Check Out" },
                    CreateSetupDotNetTask(),
                    new RestoreTask { Name = "Restore" },
                    new DotNetBuildTask { Name = "Build" },
                    new TestTask { Name = "Test", Run = testCommand }
                ]
            };

        private static TagJobV3 CreateTagJob(
            string buildJobName,
            string acceptanceJobName,
            string branchName)
        {
            var tagJob = new TagJobV3(
                runsOn: BuildMachines.UbuntuLatest,
                dependsOn: buildJobName,
                projectRelativePath: "Omniport/Omniport.csproj",
                branchName: branchName)
            {
                Name = "Tag And Release"
            };

            tagJob.Needs = [buildJobName, acceptanceJobName];
            tagJob.If = $"needs.{acceptanceJobName}.result == 'success' && {tagJob.If}";

            // These paste the release notes into a shell command, which breaks on a quote or a backtick.
            tagJob.Steps.RemoveAll(step => step.Name?.StartsWith("Display ") is true);

            // ADotNet's own release step uses actions/create-release, which is archived.
            tagJob.Steps[^1] = new GithubTask
            {
                Name = "Create GitHub Release",

                EnvironmentVariables = new Dictionary<string, string>
                {
                    { "GH_TOKEN", "${{ github.token }}" },
                    { "VERSION", "${{ steps.extract_version.outputs.version_number }}" },
                    { "NOTES", "${{ steps.extract_package_release_notes.outputs.package_release_notes }}" }
                },

                Run = "gh release create \"v$VERSION\" --verify-tag --title \"Release - v$VERSION\" --notes \"$NOTES\""
            };

            return tagJob;
        }

        // Trusted publishing: nuget.org trusts this repository's build.yml, so there is no API key to store
        // or renew. Renaming the file breaks that trust.
        private static NugetTrustedPublishingJob CreatePublishJob(string tagJobName)
        {
            var publishJob = new NugetTrustedPublishingJob(
                runsOn: BuildMachines.UbuntuLatest,
                dependsOn: tagJobName,
                dotNetVersion: DotNetVersion,
                nugetUser: "${{ secrets.NUGET_USER }}")
            {
                Name = "Publish To NuGet"
            };

            int packStep = publishJob.Steps.FindIndex(step => step is PackNugetTaskWithSymbols);

            // The default symbols format leaves *.symbols.nupkg files beside the packages, which nuget.org refuses.
            publishJob.Steps[packStep] = new GithubTask
            {
                Name = "Pack",
                Run = "dotnet pack --no-build --configuration Release --include-symbols -p:SymbolPackageFormat=snupkg"
            };

            return publishJob;
        }

        private static SetupDotNetTaskV5 CreateSetupDotNetTask() =>
            new()
            {
                Name = "Setup .NET",
                With = new TargetDotNetVersionV5 { DotNetVersion = DotNetVersion }
            };

        public void GeneratePrLintScript(string branchName)
        {
            var labelJob = new LabelJobV3(runsOn: BuildMachines.UbuntuLatest)
            {
                Name = "Label"
            };

            labelJob.Steps[0].With["script"] = LabelScript;

            var githubPipeline = new ADotNet.Models.Pipelines.GithubPipelines.DotNets.GithubPipeline
            {
                Name = "PR Linter",

                OnEvents = new ADotNet.Models.Pipelines.GithubPipelines.DotNets.Events
                {
                    PullRequest = new ADotNet.Models.Pipelines.GithubPipelines.DotNets.PullRequestEvent
                    {
                        Types = ["opened", "edited", "synchronize", "reopened", "closed"]
                    }
                },

                Jobs = new Dictionary<string, ADotNet.Models.Pipelines.GithubPipelines.DotNets.Job>
                {
                    {
                        "label",
                        labelJob
                    },
                    {
                        "requireIssueOrTask",
                        new RequireIssueOrTaskJobV2("")
                        {
                            Name = "Require Issue Or Task Association",
                        }
                    },
                }
            };

            WriteScript(githubPipeline, fileName: "prLinter.yml");
        }

        private void WriteScript(GithubPipeline githubPipeline, string fileName)
        {
            string directoryPath = "../../../../.github/workflows";
            Directory.CreateDirectory(directoryPath);

            adotNetClient.SerializeAndWriteToFile(
                adoPipeline: githubPipeline,
                path: Path.Combine(directoryPath, fileName));
        }

        // PR title prefixes recognised by the labeler. Canonical Standard list
        // (ADotNet LabelJobV3 master) extended with prefixes used in this repo:
        // PORTAL:, POC: and CONFIGURATIONS:.
        private const string LabelScript =
            """
            const prefixes = [
              'INFRA:',
              'MINOR INFRA:',
              'MEDIUM INFRA:',
              'MAJOR INFRA:',
              'PROVISIONS:',
              'RELEASES:',
              'DATA:',
              'MINOR DATA:',
              'MEDIUM DATA:',
              'MAJOR DATA:',
              'MIGRATIONS:',
              'BROKERS:',
              'MINOR BROKERS:',
              'MEDIUM BROKERS:',
              'MAJOR BROKERS:',
              'PROVIDERS:',
              'FOUNDATIONS:',
              'MINOR FOUNDATIONS:',
              'MEDIUM FOUNDATIONS:',
              'MAJOR FOUNDATIONS:',
              'PROCESSINGS:',
              'MINOR PROCESSINGS:',
              'MEDIUM PROCESSINGS:',
              'MAJOR PROCESSINGS:',
              'ORCHESTRATIONS:',
              'MINOR ORCHESTRATIONS:',
              'MEDIUM ORCHESTRATIONS:',
              'MAJOR ORCHESTRATIONS:',
              'COORDINATIONS:',
              'MINOR COORDINATIONS:',
              'MEDIUM COORDINATIONS:',
              'MAJOR COORDINATIONS:',
              'MANAGEMENTS:',
              'MINOR MANAGEMENTS:',
              'MEDIUM MANAGEMENTS:',
              'MAJOR MANAGEMENTS:',
              'AGGREGATIONS:',
              'MINOR AGGREGATIONS:',
              'MEDIUM AGGREGATIONS:',
              'MAJOR AGGREGATIONS:',
              'CONTROLLERS:',
              'MINOR CONTROLLERS:',
              'MEDIUM CONTROLLERS:',
              'MAJOR CONTROLLERS:',
              'CLIENTS:',
              'MINOR CLIENTS:',
              'MEDIUM CLIENTS:',
              'MAJOR CLIENTS:',
              'EXPOSERS:',
              'MINOR EXPOSERS:',
              'MEDIUM EXPOSERS:',
              'MAJOR EXPOSERS:',
              'BASE:',
              'MINOR BASE:',
              'MEDIUM BASE:',
              'MAJOR BASE:',
              'COMPONENTS:',
              'MINOR COMPONENTS:',
              'MEDIUM COMPONENTS:',
              'MAJOR COMPONENTS:',
              'VIEWS:',
              'MINOR VIEWS:',
              'MEDIUM VIEWS:',
              'MAJOR VIEWS:',
              'PAGES:',
              'MINOR PAGES:',
              'MEDIUM PAGES:',
              'MAJOR PAGES:',
              'PORTAL:',
              'ACCEPTANCE:',
              'MINOR ACCEPTANCE:',
              'MEDIUM ACCEPTANCE:',
              'MAJOR ACCEPTANCE:',
              'INTEGRATIONS:',
              'MINOR INTEGRATIONS:',
              'MEDIUM INTEGRATIONS:',
              'MAJOR INTEGRATIONS:',
              'CODE RUB:',
              'MINOR CODE RUB:',
              'MEDIUM CODE RUB:',
              'MAJOR CODE RUB:',
              'MINOR FIX:',
              'MEDIUM FIX:',
              'MAJOR FIX:',
              'DOCUMENTATION:',
              'CONFIG:',
              'CONFIGURATIONS:',
              'STANDARD:',
              'DESIGN:',
              'MINOR DESIGN:',
              'MEDIUM DESIGN:',
              'MAJOR DESIGN:',
              'BUSINESS:',
              'POC:',
              'PLANNING:',
              'MINOR PLANNING:',
              'MAJOR PLANNING:',
              'MENTORSHIP:',
              'MINOR MENTORSHIP:',
              'MAJOR MENTORSHIP:',
              'DISCUSSION:',
              'MINOR DISCUSSION:',
              'MAJOR DISCUSSION:',
              'IMPORTS:',
              'REVIEWS:',
              'STATUS:'
            ];

            const pullRequest = context.payload.pull_request;

            if (!pullRequest) {
              console.log('No pull request context available.');
              return;
            }

            const title = context.payload.pull_request.title;
            const existingLabels = context.payload.pull_request.labels.map(label => label.name);

            for (const prefix of prefixes) {
              if (title.startsWith(prefix)) {
                const label = prefix.slice(0, -1);
                if (!existingLabels.includes(label)) {
                  console.log(`Applying label: ${label}`);
                  await github.rest.issues.addLabels({
                    owner: context.repo.owner,
                    repo: context.repo.repo,
                    issue_number: context.payload.pull_request.number,
                    labels: [label]
                  });
                }
                break;
              }
            }
            """;
    }
}
