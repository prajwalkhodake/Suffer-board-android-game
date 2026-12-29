using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using Skyrift.Services.Abstractions;

namespace Skyrift.Services.Adapters
{
    /// <summary>Anonymous-first auth mock (TECH_DOC §4.17). Sign-in is optional and never blocks play.</summary>
    public sealed class MockAuthService : IAuthService
    {
        private readonly string _userId;

        public string UserId => _userId;
        public bool IsSignedIn { get; private set; }
        public string LinkedProvider { get; private set; }

        public MockAuthService(bool initiallySignedIn = true, string userId = "local_player")
        {
            _userId = string.IsNullOrEmpty(userId) ? "local_player" : userId;
            IsSignedIn = initiallySignedIn;
        }

        public Task<Result> SignInAnonymouslyAsync(CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            IsSignedIn = true;
            return Task.FromResult(Result.Ok());
        }

        public Task<Result> LinkAccountAsync(string provider, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            if (string.IsNullOrEmpty(provider)) return Task.FromResult(Result.Fail(ErrorCodes.InvalidArgument, "Provider is required."));
            LinkedProvider = provider;
            IsSignedIn = true;
            return Task.FromResult(Result.Ok());
        }
    }
}
