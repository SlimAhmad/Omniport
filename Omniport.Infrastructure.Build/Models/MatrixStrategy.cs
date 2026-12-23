using ADotNet.Models.Pipelines.GithubPipelines.DotNets;
using YamlDotNet.Serialization;

namespace Omniport.Infrastructure.Models
{
    // ADotNet's strategy has no fail-fast, which GitHub turns on by default.
    internal class MatrixStrategy : Strategy
    {
        [YamlMember(Alias = "fail-fast")]
        public bool FailFast { get; set; }
    }
}
