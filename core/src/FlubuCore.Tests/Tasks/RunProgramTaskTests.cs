using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using FlubuCore.Tasks;
using FlubuCore.Tasks.Process;
using Microsoft.DotNet.Cli.Utils;
using NSubstitute;
using Xunit;

namespace FlubuCore.Tests.Tasks
{
    [Collection(nameof(FlubuTestCollection))]
    public class RunProgramTaskTests : FlubuTestBase
    {
        private readonly FlubuTestFixture _fixture;
        private readonly ICommandFactory _commandFactory = Substitute.For<ICommandFactory>();
        private readonly ICommand _command = Substitute.For<ICommand>();

        public RunProgramTaskTests(FlubuTestFixture fixture)
            : base(fixture.LoggerFactory)
        {
            _fixture = fixture;
        }

        [Fact]
        public void ExecuteDotNetCommandWithFullPath()
        {
            var fileName = GetOsPlatform() == OSPlatform.Windows ? "C:\\Program Files\\dotnet\\dotnet.exe" : "/usr/bin/dotnet";
            string currentFolder = Directory.GetCurrentDirectory();
            var path = Path.GetFullPath(fileName);
            _commandFactory.Create(path, Arg.Is<IEnumerable<string>>(x => x.SequenceEqual(new[] { "--version" })), null, "Debug").Returns(_command);

            _command.CaptureStdErr().Returns(_command);
            _command.CaptureStdOut().Returns(_command);
            _command.WorkingDirectory(currentFolder).Returns(_command);
            _command.OnErrorLine(Arg.Any<Action<string>>()).Returns(_command);
            _command.OnOutputLine(Arg.Any<Action<string>>()).Returns(_command);
            _command.Execute().Returns(new CommandResult(new ProcessStartInfo { Arguments = "aa" }, 0, string.Empty, string.Empty));

            RunProgramTask task = new RunProgramTask(_commandFactory, fileName);

            int res = task
                .WithArguments("--version")
                .Execute(Context);

            Assert.Equal(0, res);
        }

        [Fact]
        public void ExecuteCommand()
        {
            string currentFolder = Directory.GetCurrentDirectory();

            _commandFactory.Create("git", Arg.Is<IEnumerable<string>>(x => x.SequenceEqual(new[] { "--version" })), null, "Debug").Returns(_command);

            _command.CaptureStdErr().Returns(_command);
            _command.CaptureStdOut().Returns(_command);
            _command.WorkingDirectory(currentFolder).Returns(_command);
            _command.OnErrorLine(Arg.Any<Action<string>>()).Returns(_command);
            _command.OnOutputLine(Arg.Any<Action<string>>()).Returns(_command);
            _command.Execute().Returns(new CommandResult(new ProcessStartInfo { Arguments = "aa" }, 0, string.Empty, string.Empty));

            RunProgramTask task = new RunProgramTask(_commandFactory, "git");

            int res = task
                .WithArguments("--version")
                .Execute(Context);

            Assert.Equal(0, res);
        }

        [Fact]
        public void ResolveExecutableWithDefaultWorkingFolder()
        {
            string currentFolder = Directory.GetCurrentDirectory();
            string file = Directory.EnumerateFiles(currentFolder).FirstOrDefault();
            string command = Path.GetFileName(file);

            _commandFactory.Create(file, Arg.Is<IEnumerable<string>>(x => !x.Any()), null, "Debug").Returns(_command);

            _command.CaptureStdErr().Returns(_command);
            _command.CaptureStdOut().Returns(_command);
            _command.WorkingDirectory(currentFolder).Returns(_command);
            _command.OnErrorLine(Arg.Any<Action<string>>()).Returns(_command);
            _command.OnOutputLine(Arg.Any<Action<string>>()).Returns(_command);
            _command.Execute().Returns(new CommandResult(new ProcessStartInfo { Arguments = "aa" }, 0, string.Empty, string.Empty));

            RunProgramTask task = new RunProgramTask(_commandFactory, command);

            task
                .ExecuteVoid(Context);
        }

        [Fact]
        public void ResolveExecutableWithWorkingFolderSet()
        {
            string currentFolder = Directory.GetCurrentDirectory();
            string file = Directory.EnumerateFiles(currentFolder).FirstOrDefault();
            string command = Path.GetFileName(file);

            _commandFactory.Create(file, Arg.Is<IEnumerable<string>>(x => !x.Any()), null, "Debug").Returns(_command);

            _command.CaptureStdErr().Returns(_command);
            _command.CaptureStdOut().Returns(_command);
            _command.WorkingDirectory("test").Returns(_command);
            _command.OnErrorLine(Arg.Any<Action<string>>()).Returns(_command);
            _command.OnOutputLine(Arg.Any<Action<string>>()).Returns(_command);
            _command.Execute().Returns(new CommandResult(new ProcessStartInfo { Arguments = "aa" }, 0, string.Empty, string.Empty));

            RunProgramTask task = new RunProgramTask(_commandFactory, command);

            task
                .WorkingFolder("test")
                .ExecuteVoid(Context);
        }

        [Fact]
        public void CaptureOutput()
        {
            Action<string> onOutput = null, onError = null;

            _commandFactory.Create("gitversion", Arg.Is<IEnumerable<string>>(x => !x.Any()), null, "Debug").Returns(_command);

            _command.CaptureStdErr().Returns(_command);
            _command.CaptureStdOut().Returns(_command);
            _command.WorkingDirectory(Arg.Any<string>()).Returns(_command);
            _command.Execute().Returns(new CommandResult(new ProcessStartInfo { Arguments = "aa" }, 0, string.Empty, string.Empty));
            _command.OnOutputLine(Arg.Do<Action<string>>(action => onOutput = action)).Returns(_command);
            _command.OnErrorLine(Arg.Do<Action<string>>(action => onError = action)).Returns(_command);

            var task = new RunProgramTask(_commandFactory, "gitversion");

            int res = task.CaptureOutput()
                          .CaptureErrorOutput()
                          .WithOutputLogLevel(LogLevel.None)
                          .Execute(Context);

            onOutput?.Invoke("output line 1");
            onOutput?.Invoke("output line 2");
            onError?.Invoke("error line 1");
            onError?.Invoke("error line 2");

            string output = task.GetOutput()?.Replace("\r", string.Empty)?.Replace("\n", string.Empty);
            string outputError = task.GetErrorOutput()?.Replace("\r", string.Empty)?.Replace("\n", string.Empty);

            Assert.Equal(0, res);
            Assert.Equal("output line 1output line 2", output);
            Assert.Equal("error line 1error line 2", outputError);
        }
    }
}
