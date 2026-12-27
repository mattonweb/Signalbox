namespace AgentGitCredential.Test.Unit.Services;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AgentGitCredential.Entities;
using AgentGitCredential.Services;
using AgentGitCredential.Test.Unit.TestDoubles;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

/// <summary>Tests for <see cref="CommandDispatcher"/>: the git credential protocol end to end, without GitHub.</summary>
[TestClass]
public sealed class CommandDispatcherTests
{
    private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 10, 18, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A get for a registered github.com repository answers with the token user name and the token.</summary>
    /// <returns>A task.</returns>
    [TestMethod]
    public async Task RunAsync_GetForRegisteredRepository_WritesUsernameAndPassword()
    {
        using (TemporaryStore store = new TemporaryStore())
        {
            RegistrationStore registrations = Registered(store, new RepositoryName("mattonweb", "City"));
            Mock<IInstallationTokenClient> client = new Mock<IInstallationTokenClient>();
            client.Setup(c => c.MintAsync(It.IsAny<AppRegistration>(), It.IsAny<CancellationToken>())).ReturnsAsync(new InstallationToken("ghs_city", Now.AddHours(1)));
            using (StringReader input = new StringReader("protocol=https\nhost=github.com\npath=mattonweb/City.git\n\n"))
            using (StringWriter output = new StringWriter())
            {
                CommandDispatcher dispatcher = Dispatcher(store, registrations, client.Object, input, output);

                int exitCode = await dispatcher.RunAsync(["get"]).ConfigureAwait(false);

                Assert.AreEqual(0, exitCode);
                Assert.AreEqual("username=x-access-token" + Environment.NewLine + "password=ghs_city" + Environment.NewLine, output.ToString());
            }
        }
    }

    /// <summary>A get for a host that is not github.com writes nothing, so git moves on.</summary>
    /// <returns>A task.</returns>
    [TestMethod]
    public async Task RunAsync_GetForOtherHost_WritesNothing()
    {
        using (TemporaryStore store = new TemporaryStore())
        {
            RegistrationStore registrations = Registered(store, new RepositoryName("mattonweb", "City"));
            Mock<IInstallationTokenClient> client = new Mock<IInstallationTokenClient>(MockBehavior.Strict);
            using (StringReader input = new StringReader("protocol=https\nhost=gitlab.com\npath=mattonweb/City.git\n\n"))
            using (StringWriter output = new StringWriter())
            {
                CommandDispatcher dispatcher = Dispatcher(store, registrations, client.Object, input, output);

                int exitCode = await dispatcher.RunAsync(["get"]).ConfigureAwait(false);

                Assert.AreEqual(0, exitCode);
                Assert.AreEqual(string.Empty, output.ToString());
            }
        }
    }

    /// <summary>A get for an unregistered repository writes nothing and never calls GitHub.</summary>
    /// <returns>A task.</returns>
    [TestMethod]
    public async Task RunAsync_GetForUnregisteredRepository_WritesNothing()
    {
        using (TemporaryStore store = new TemporaryStore())
        {
            RegistrationStore registrations = Registered(store, new RepositoryName("mattonweb", "City"));
            Mock<IInstallationTokenClient> client = new Mock<IInstallationTokenClient>(MockBehavior.Strict);
            using (StringReader input = new StringReader("protocol=https\nhost=github.com\npath=mattonweb/Other.git\n\n"))
            using (StringWriter output = new StringWriter())
            {
                CommandDispatcher dispatcher = Dispatcher(store, registrations, client.Object, input, output);

                int exitCode = await dispatcher.RunAsync(["get"]).ConfigureAwait(false);

                Assert.AreEqual(0, exitCode);
                Assert.AreEqual(string.Empty, output.ToString());
            }
        }
    }

    /// <summary>Store and erase are accepted and ignored.</summary>
    /// <returns>A task.</returns>
    [TestMethod]
    public async Task RunAsync_StoreAndErase_ReturnZero()
    {
        using (TemporaryStore store = new TemporaryStore())
        {
            RegistrationStore registrations = Registered(store, new RepositoryName("mattonweb", "City"));
            Mock<IInstallationTokenClient> client = new Mock<IInstallationTokenClient>(MockBehavior.Strict);
            using (StringReader input = new StringReader(string.Empty))
            using (StringWriter output = new StringWriter())
            {
                CommandDispatcher dispatcher = Dispatcher(store, registrations, client.Object, input, output);

                Assert.AreEqual(0, await dispatcher.RunAsync(["store"]).ConfigureAwait(false));
                Assert.AreEqual(0, await dispatcher.RunAsync(["erase"]).ConfigureAwait(false));
            }
        }
    }

    /// <summary>With an alias set, a get for the aliased repository answers with the alias target's token.</summary>
    /// <returns>A task.</returns>
    [TestMethod]
    public async Task RunAsync_GetForAliasedRepository_UsesTargetRegistration()
    {
        using (TemporaryStore store = new TemporaryStore())
        {
            RegistrationStore registrations = Registered(store, new RepositoryName("mattonweb", "documents-coding-agent-build-orders#cdo"));
            Mock<IInstallationTokenClient> client = new Mock<IInstallationTokenClient>();
            client.Setup(c => c.MintAsync(It.IsAny<AppRegistration>(), It.IsAny<CancellationToken>())).ReturnsAsync(new InstallationToken("ghs_cdo", Now.AddHours(1)));
            RepositoryAliases aliases = RepositoryAliases.Parse("mattonweb/documents-coding-agent-build-orders=mattonweb/documents-coding-agent-build-orders#cdo");
            using (StringReader input = new StringReader("protocol=https\nhost=github.com\npath=mattonweb/documents-coding-agent-build-orders.git\n\n"))
            using (StringWriter output = new StringWriter())
            {
                CommandDispatcher dispatcher = Dispatcher(store, registrations, aliases, client.Object, input, output);

                int exitCode = await dispatcher.RunAsync(["get"]).ConfigureAwait(false);

                Assert.AreEqual(0, exitCode);
                Assert.AreEqual("username=x-access-token" + Environment.NewLine + "password=ghs_cdo" + Environment.NewLine, output.ToString());
            }
        }
    }

    /// <summary>With an alias set, a get for the aliased repository ignores a registration under the plain title.</summary>
    /// <returns>A task.</returns>
    [TestMethod]
    public async Task RunAsync_GetForAliasedRepository_IgnoresPlainRegistration()
    {
        using (TemporaryStore store = new TemporaryStore())
        {
            RegistrationStore registrations = Registered(store, new RepositoryName("mattonweb", "documents-coding-agent-build-orders"));
            Mock<IInstallationTokenClient> client = new Mock<IInstallationTokenClient>(MockBehavior.Strict);
            RepositoryAliases aliases = RepositoryAliases.Parse("mattonweb/documents-coding-agent-build-orders=mattonweb/documents-coding-agent-build-orders#cdo");
            using (StringReader input = new StringReader("protocol=https\nhost=github.com\npath=mattonweb/documents-coding-agent-build-orders.git\n\n"))
            using (StringWriter output = new StringWriter())
            {
                CommandDispatcher dispatcher = Dispatcher(store, registrations, aliases, client.Object, input, output);

                int exitCode = await dispatcher.RunAsync(["get"]).ConfigureAwait(false);

                Assert.AreEqual(0, exitCode);
                Assert.AreEqual(string.Empty, output.ToString());
            }
        }
    }

    /// <summary>The token command resolves the alias the same way, so the gh shim needs no change.</summary>
    /// <returns>A task.</returns>
    [TestMethod]
    public async Task RunAsync_TokenForAliasedRepository_PrintsTargetToken()
    {
        using (TemporaryStore store = new TemporaryStore())
        {
            RegistrationStore registrations = Registered(store, new RepositoryName("mattonweb", "documents-coding-agent-build-orders#cdo"));
            Mock<IInstallationTokenClient> client = new Mock<IInstallationTokenClient>();
            client.Setup(c => c.MintAsync(It.IsAny<AppRegistration>(), It.IsAny<CancellationToken>())).ReturnsAsync(new InstallationToken("ghs_cdo", Now.AddHours(1)));
            RepositoryAliases aliases = RepositoryAliases.Parse("mattonweb/documents-coding-agent-build-orders=mattonweb/documents-coding-agent-build-orders#cdo");
            using (StringReader input = new StringReader(string.Empty))
            using (StringWriter output = new StringWriter())
            {
                CommandDispatcher dispatcher = Dispatcher(store, registrations, aliases, client.Object, input, output);

                int exitCode = await dispatcher.RunAsync(["token", "--repository", "mattonweb/documents-coding-agent-build-orders"]).ConfigureAwait(false);

                Assert.AreEqual(0, exitCode);
                Assert.AreEqual("ghs_cdo" + Environment.NewLine, output.ToString());
            }
        }
    }

    /// <summary>The rename command moves the registration to the new name and says what it did.</summary>
    /// <returns>A task.</returns>
    [TestMethod]
    public async Task RunAsync_Rename_MovesRegistrationAndSaysSo()
    {
        using (TemporaryStore store = new TemporaryStore())
        {
            RegistrationStore registrations = Registered(store, new RepositoryName("mattonweb", "City"));
            Mock<IInstallationTokenClient> client = new Mock<IInstallationTokenClient>(MockBehavior.Strict);
            using (StringReader input = new StringReader(string.Empty))
            using (StringWriter output = new StringWriter())
            {
                CommandDispatcher dispatcher = Dispatcher(store, registrations, client.Object, input, output);

                int exitCode = await dispatcher.RunAsync(["rename", "--from", "mattonweb/City", "--to", "mattonweb/Town"]).ConfigureAwait(false);

                Assert.AreEqual(0, exitCode);
                Assert.AreEqual("Renamed the registration mattonweb/City to mattonweb/Town." + Environment.NewLine, output.ToString());
                Assert.IsNull(registrations.Find(new RepositoryName("mattonweb", "City")));
                Assert.IsNotNull(registrations.Find(new RepositoryName("mattonweb", "Town")));
            }
        }
    }

    private static RegistrationStore Registered(TemporaryStore store, RepositoryName repository)
    {
        RegistrationStore registrations = new RegistrationStore(store.Location, new PasswordKeySource());
        registrations.Create();
        registrations.Save(new AppRegistration
        {
            Repository = repository,
            AppId = new AppId(1),
            InstallationId = new InstallationId(2),
            PrivateKey = TestKeys.NewPrivateKey(),
        });
        return registrations;
    }

    private static CommandDispatcher Dispatcher(TemporaryStore store, RegistrationStore registrations, IInstallationTokenClient client, TextReader input, TextWriter output)
    {
        return Dispatcher(store, registrations, RepositoryAliases.None, client, input, output);
    }

    private static CommandDispatcher Dispatcher(TemporaryStore store, RegistrationStore registrations, RepositoryAliases aliases, IInstallationTokenClient client, TextReader input, TextWriter output)
    {
        TokenCache cache = new TokenCache(store.Location, new FixedTimeProvider(Now));
        TokenProvider tokens = new TokenProvider(registrations, cache, client);
        return new CommandDispatcher(registrations, tokens, aliases, input, output);
    }
}
