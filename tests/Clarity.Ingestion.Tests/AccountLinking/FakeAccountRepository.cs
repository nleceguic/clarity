using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;

namespace Clarity.Ingestion.Tests.AccountLinking;

internal sealed class FakeAccountRepository : IAccountRepository
{
    private readonly Dictionary<Guid, Account> _byId = [];

    public int AddCallCount { get; private set; }
    public int UpdateCallCount { get; private set; }

    public void Seed(Account account) => _byId[account.Id] = account;

    public Task<Account?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_byId.GetValueOrDefault(id));

    public Task<Account?> GetByPuuidAsync(string puuid, CancellationToken cancellationToken = default) =>
        Task.FromResult(_byId.Values.SingleOrDefault(a => a.Puuid == puuid));

    public Task<Account?> GetByPlayerAndRegionAsync(
        Guid playerId, string region, CancellationToken cancellationToken = default) =>
        Task.FromResult(_byId.Values.SingleOrDefault(a => a.PlayerId == playerId && a.Region == region));

    public Task<List<Account>> GetAllByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_byId.Values.Where(a => a.PlayerId == playerId).ToList());

    public Task AddAsync(Account account, CancellationToken cancellationToken = default)
    {
        AddCallCount++;
        _byId[account.Id] = account;
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Account account, CancellationToken cancellationToken = default)
    {
        UpdateCallCount++;
        _byId[account.Id] = account;
        return Task.CompletedTask;
    }
}
