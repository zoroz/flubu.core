using System.Collections.Generic;
using FlubuCore.Commanding;
using FlubuCore.IO.Wrappers;
using FlubuCore.Scripting;
using McMaster.Extensions.CommandLineUtils;
using NSubstitute;
using Xunit;

namespace FlubuCore.Tests.Commanding
{
    public class CommandParserTests
    {
        private readonly FlubuCommandParser _parser;

        private readonly IFlubuConfigurationProvider _flubuConfigurationProvider;

        private readonly IFileWrapper _file;

        private readonly IBuildScriptLocator _buildScriptLocator;

        public CommandParserTests()
        {
            _file = Substitute.For<IFileWrapper>();
            _buildScriptLocator = Substitute.For<IBuildScriptLocator>();
            _flubuConfigurationProvider = Substitute.For<IFlubuConfigurationProvider>();

            var cmdApp = new CommandLineApplication()
            {
                UnrecognizedArgumentHandling = UnrecognizedArgumentHandling.CollectAndContinue
            };
            _parser = new FlubuCommandParser(cmdApp, _flubuConfigurationProvider, _buildScriptLocator, _file);
        }

        [Theory]
        [InlineData("-h")]
        [InlineData("--help")]
        [InlineData("-?")]
        public void ParseHelp(string value)
        {
            var res = _parser.Parse(new[] { value });

            Assert.True(res.Help);
        }

        [Fact]
        public void ParseVersion_IsARunnerOption_NotAScriptArgument()
        {
            var res = _parser.Parse(new[] { "--version" });

            Assert.DoesNotContain("version", res.ScriptArguments.Keys);
            Assert.Contains("--version", res.FlubuHelpText);
        }

        [Fact]
        public void ParseVersionWithValue_StaysAScriptArgument()
        {
            var res = _parser.Parse(new[] { "compile", "-version=1.2.3" });

            Assert.Equal("1.2.3", res.ScriptArguments["version"]);
        }

        [Theory]
        [InlineData("compile")]
        [InlineData("test")]
        [InlineData("package")]
        public void ParseOneCommand(string value)
        {
            var res = _parser.Parse(new[] { value });

            Assert.Equal(value, res.MainCommands[0]);
            Assert.Empty(res.AdditionalOptions);
            Assert.False(res.Help);
        }

        [Theory]
        [InlineData("compile")]
        [InlineData("test")]
        [InlineData("package")]
        public void ParseMultipleCommands(string value)
        {
            var res = _parser.Parse(new[] { value, "-another", "-another1" });

            Assert.Equal(value, res.MainCommands[0]);
            Assert.Equal(2, res.ScriptArguments.Count);
            Assert.False(res.Help);
        }

        [Theory]
        [InlineData("-s")]
        [InlineData("--script")]
        public void ParseScript(string value)
        {
            var res = _parser.Parse(new[] { "test", value, "b.cs" });

            Assert.Equal("b.cs", res.Script);
            Assert.Empty(res.ScriptArguments);
        }

        [Fact]
        public void GetDefaultScriptArgumentWhenKeyNotFound()
        {
            var res = _parser.Parse(new[] { "test", "-s", "b.cs", "--Password=pass=qq" });
            Assert.Single(res.ScriptArguments);
            Assert.Null(res.ScriptArguments["NonExist"]);
        }

        [Fact]
        public void ParseEmpty()
        {
            var res = _parser.Parse(new string[0]);

            Assert.False(res.Help);
        }

        [Fact]
        public void ParseNull()
        {
            var res = _parser.Parse(null);
            Assert.False(res.Help);
        }

        [Fact]
        public void ParseScriptArguments()
        {
            var res = _parser.Parse(new[] { "test", "-s", "b.cs", "-User=Test", "--Password=pass" });
            Assert.Equal(2, res.ScriptArguments.Count);
            Assert.Equal("Test", res.ScriptArguments["User"]);
            Assert.Equal("pass", res.ScriptArguments["Password"]);
        }

        [Fact]
        public void ParseScriptArguments2()
        {
            var res = _parser.Parse(new[] { "test", "-s", "b.cs", "--Password=pass=qq" });
            Assert.Single(res.ScriptArguments);
            Assert.Equal("pass=qq", res.ScriptArguments["Password"]);
        }

        [Fact]
        public void ParseScriptArgumentsWithConfigurutarionOptions()
        {
            _flubuConfigurationProvider.GetConfiguration("flubusettings.json").Returns(new Dictionary<string, string>() { { "option1", "value1" }, { "option2", "value2" }, { "option3", "value3" } });
            var res = _parser.Parse(new[] { "test", "-s", "b.cs", "--option3=valueFromCommandLine" });
            Assert.Equal(3, res.ScriptArguments.Count);
            Assert.Equal("value1", res.ScriptArguments["option1"]);
            Assert.Equal("value2", res.ScriptArguments["option2"]);
            Assert.Equal("valueFromCommandLine", res.ScriptArguments["option3"]);
        }
    }
}