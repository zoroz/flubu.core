using System;
using FlubuCore.Context;
using FlubuCore.IO.Wrappers;
using FlubuCore.Tasks.Versioning;
using NSubstitute;
using Xunit;

namespace FlubuCore.Tests.Tasks
{
    [Collection(nameof(FlubuTestCollection))]
    public class UpdateNetCoreVersionTaskUnitTests : FlubuTestBase
    {
        private readonly FlubuTestFixture _fixture;

        private readonly IFileWrapper _file;

        private readonly IPathWrapper _path;

        public UpdateNetCoreVersionTaskUnitTests(FlubuTestFixture fixture)
            : base(fixture.LoggerFactory)
        {
            _file = Substitute.For<IFileWrapper>();
            _path = Substitute.For<IPathWrapper>();
            _fixture = fixture;
        }

        [Fact]
        public void MissingFileWithOneProp()
        {
            Context.SetBuildVersion(Context.SetBuildVersion(new BuildVersion() { Version = new Version(1, 1, 2, 2) }));

            UpdateNetCoreVersionTask task = new UpdateNetCoreVersionTask(_path, _file, "nonext.json")
                .AdditionalProp("dep.test");

            TaskExecutionException e = Assert.Throws<TaskExecutionException>(() => task.ExecuteVoid(Context));

            Assert.Single(task.AdditionalProperties);
            Assert.Equal(1, e.ErrorCode);
        }

        [Fact]
        public void MissingFileWithProps()
        {
            Context.SetBuildVersion(Context.SetBuildVersion(new BuildVersion() { Version = new Version(1, 1, 2, 2) }));

            UpdateNetCoreVersionTask task = new UpdateNetCoreVersionTask(_path, _file, "nonext.json")
                .AdditionalProp("dep.test", "dep.test1", "dep.test2");

            TaskExecutionException e = Assert.Throws<TaskExecutionException>(() => task.ExecuteVoid(Context));

            Assert.Equal(3, task.AdditionalProperties.Count);
            Assert.Equal(1, e.ErrorCode);
        }
    }
}
