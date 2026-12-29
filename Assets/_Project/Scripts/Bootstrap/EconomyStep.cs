using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using Skyrift.Core.Diagnostics;
using Skyrift.Core.Services;
using Skyrift.Core.Time;
using Skyrift.Data;
using Skyrift.Economy;

namespace Skyrift.Bootstrap
{
    /// <summary>
    /// Slot 68 — wallet, reward granter and reward table resolver (TECH_DOC §4.1, §4.13). Runs after the
    /// catalog so reward tables exist, and before Meta and RunSystems, which both spend and grant through
    /// the wallet. Every currency mutation in the game flows through this one wallet.
    /// </summary>
    public sealed class EconomyStep : IBootstrapStep
    {
        public int Order => BootstrapOrder.Economy;
        public string Name => "Economy";

        public Task<Result> ExecuteAsync(BootstrapContext context, CancellationToken ct)
        {
            IServiceContainer services = context.Services;
            IGameDatabase database = services.Resolve<IGameDatabase>();
            IClock clock = services.Resolve<IClock>();

            var wallet = new Wallet(context.Bus, clock, context.Log);
            services.Register<IWallet>(wallet);

            var granter = new RewardGranter(wallet, context.Bus);
            services.Register<IRewardGranter>(granter);

            var resolver = new RewardTableResolver(database, granter, context.Bus, PlayerLevel);
            services.Register<IRewardTableResolver>(resolver);

            context.Log.Info(LogChannel.Bootstrap,
                $"Economy ready: {database.RewardTables.Count} reward table(s).");

            return Task.FromResult(Result.Ok());
        }

        // M3's progression supplies the account level; until then every reward table row is level-eligible.
        private static int PlayerLevel() => 1;
    }
}
