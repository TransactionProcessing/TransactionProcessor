using System;

namespace TransactionProcessor.IntegrationTests.Common
{
    using Ductus.FluentDocker.Services;
    using Ductus.FluentDocker.Services.Extensions;
    using global::TransactionProcessing.Shared.IntegrationTesting;
    using Reqnroll;
    using Shouldly;
    using System.Threading;
    using System.Threading.Tasks;
    using TransactionProcessing.Shared.IntegrationTesting.TestContainers;

    //[Binding]
    //public class Setup
    //{
    //    public static (String usename, String password) SqlCredentials = ("sa", "thisisalongpassword123!");

    //    public static async Task GlobalSetup(DockerHelper dockerHelper)
    //    {
    //        ShouldlyConfiguration.DefaultTaskTimeout = TimeSpan.FromMinutes(5);
    //    }


    //}

    [Binding]
    public class Setup {

        public static (String usename, String password) SqlCredentials = ("sa", "thisisalongpassword123!");

        public static SqlServerTestRunFixture? Sql { get; private set; }

        public static async Task GlobalSetup(DockerHelper dockerHelper)
        {
            ShouldlyConfiguration.DefaultTaskTimeout = TimeSpan.FromMinutes(5);
        }

        [BeforeTestRun]
        public static async Task StartSql() {
            Sql = await SqlServerTestRunFixture.StartAsync();
        }

        [AfterTestRun]
        public static async Task StopSql() {
            if (Sql is not null) {
                await Sql.DisposeAsync();
                Sql = null;
            }
        }
    }

}
