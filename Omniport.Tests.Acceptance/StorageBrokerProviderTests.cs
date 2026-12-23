using System.Data.Common;
using EFxceptions.Models.Exceptions;
using Microsoft.EntityFrameworkCore;
using Omniport.Tests.Acceptance.Brokers;
using Omniport.Tests.Acceptance.Models;

namespace Omniport.Tests.Acceptance
{
    // Every test runs on each database: a service must not notice which one it is using.
    public abstract class StorageBrokerProviderTests(ProviderFixture fixture)
    {
        private static Account CreateAccount() => new()
        {
            Id = Guid.NewGuid(),
            Email = $"{Guid.NewGuid():N}@example.com",
            CreatedDate = DateTimeOffset.UtcNow
        };

        private async Task<Account> InsertAccountAsync()
        {
            Account account = CreateAccount();
            await SaveAsync(storageBroker => storageBroker.Add(account));

            return account;
        }

        private async Task SaveAsync(Action<StorageBroker> change)
        {
            await using StorageBroker storageBroker = fixture.CreateStorageBroker();
            change(storageBroker);
            await storageBroker.SaveChangesAsync();
        }

        private async Task<Account> SelectAccountAsync(Guid accountId)
        {
            await using StorageBroker storageBroker = fixture.CreateStorageBroker();

            return await storageBroker.Accounts.SingleAsync(account => account.Id == accountId);
        }

        [Fact]
        public async Task ShouldThrowDuplicateKeyExceptionOnSameKeyAsync()
        {
            Account account = await InsertAccountAsync();
            Account sameKeyAccount = CreateAccount();
            sameKeyAccount.Id = account.Id;

            await Assert.ThrowsAsync<DuplicateKeyException>(() =>
                SaveAsync(storageBroker => storageBroker.Add(sameKeyAccount)));
        }

        [Fact]
        public async Task ShouldThrowDuplicateKeyWithUniqueIndexExceptionWhateverTheLetterCaseAsync()
        {
            Account account = await InsertAccountAsync();
            Account sameEmailAccount = CreateAccount();
            sameEmailAccount.Email = account.Email.ToUpperInvariant();

            await Assert.ThrowsAsync<DuplicateKeyWithUniqueIndexException>(() =>
                SaveAsync(storageBroker => storageBroker.Add(sameEmailAccount)));
        }

        [Fact]
        public void ShouldThrowDuplicateKeyExceptionWhenNotAsync()
        {
            Account account = CreateAccount();
            using StorageBroker firstStorageBroker = fixture.CreateStorageBroker();
            using StorageBroker secondStorageBroker = fixture.CreateStorageBroker();
            firstStorageBroker.Add(account);
            firstStorageBroker.SaveChanges();
            Account sameKeyAccount = CreateAccount();
            sameKeyAccount.Id = account.Id;
            secondStorageBroker.Add(sameKeyAccount);

            Assert.Throws<DuplicateKeyException>(() => secondStorageBroker.SaveChanges());
        }

        [Fact]
        public async Task ShouldLeaveRowsOutsideTheFilterOutOfTheUniqueIndexAsync()
        {
            Account account = CreateAccount();
            account.IsClosed = true;
            Account sameEmailAccount = CreateAccount();
            sameEmailAccount.Email = account.Email;

            await SaveAsync(storageBroker => storageBroker.AddRange(account, sameEmailAccount));

            Assert.Equal(account.Email, (await SelectAccountAsync(sameEmailAccount.Id)).Email);
        }

        [Fact]
        public async Task ShouldThrowForeignKeyConstraintConflictExceptionOnMissingParentAsync()
        {
            var entry = new Entry { Id = Guid.NewGuid(), AccountId = Guid.NewGuid() };

            await Assert.ThrowsAsync<ForeignKeyConstraintConflictException>(() =>
                SaveAsync(storageBroker => storageBroker.Add(entry)));
        }

        [Fact]
        public async Task ShouldThrowDbUpdateExceptionOnAnyOtherErrorAsync()
        {
            Account account = await InsertAccountAsync();

            var entry = new Entry
            {
                Id = Guid.NewGuid(),
                AccountId = account.Id,
                Name = "longer than ten letters"
            };

            await Assert.ThrowsAnyAsync<DbUpdateException>(() =>
                SaveAsync(storageBroker => storageBroker.Add(entry)));
        }

        [Fact]
        public async Task ShouldRefuseStaleChangeAsync()
        {
            Account account = await InsertAccountAsync();
            Account firstCopy = await SelectAccountAsync(account.Id);
            Account secondCopy = await SelectAccountAsync(account.Id);
            firstCopy.Balance = 10;
            secondCopy.Balance = 20;
            await SaveAsync(storageBroker => storageBroker.Update(firstCopy));

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
                SaveAsync(storageBroker => storageBroker.Update(secondCopy)));

            Assert.Equal(10, (await SelectAccountAsync(account.Id)).Balance);
        }

        [Fact]
        public async Task ShouldKeepRowVersionUsableAfterEachSaveAsync()
        {
            Account account = await InsertAccountAsync();
            account.Balance = 10;
            await SaveAsync(storageBroker => storageBroker.Update(account));
            account.Balance = 20;
            await SaveAsync(storageBroker => storageBroker.Update(account));

            Assert.Equal(20, (await SelectAccountAsync(account.Id)).Balance);
        }

        [Fact]
        public async Task ShouldSaveAgainAfterFailedSaveAsync()
        {
            Account otherAccount = await InsertAccountAsync();
            Account account = await InsertAccountAsync();
            string email = account.Email;
            account.Email = otherAccount.Email;

            await Assert.ThrowsAsync<DuplicateKeyWithUniqueIndexException>(() =>
                SaveAsync(storageBroker => storageBroker.Update(account)));

            account.Email = email;
            account.Balance = 30;
            await SaveAsync(storageBroker => storageBroker.Update(account));

            Assert.Equal(30, (await SelectAccountAsync(account.Id)).Balance);
        }

        [Fact]
        public async Task ShouldStoreAndFindTimeWithOffsetAsync()
        {
            Account account = CreateAccount();
            account.CreatedDate = new DateTimeOffset(2026, 12, 23, 14, 0, 0, TimeSpan.FromHours(1));
            await SaveAsync(storageBroker => storageBroker.Add(account));
            await using StorageBroker storageBroker = fixture.CreateStorageBroker();

            bool isFound = await storageBroker.Accounts.AnyAsync(storedAccount =>
                storedAccount.Id == account.Id && storedAccount.CreatedDate == account.CreatedDate);

            Assert.True(isFound);
            Assert.Equal(account.CreatedDate, (await SelectAccountAsync(account.Id)).CreatedDate);
        }

        [Fact]
        public async Task ShouldFindTextWhateverTheLetterCaseAsync()
        {
            Account account = await InsertAccountAsync();
            string email = account.Email.ToUpperInvariant();
            await using StorageBroker storageBroker = fixture.CreateStorageBroker();
            IQueryable<Account> accounts = storageBroker.Accounts;

            Assert.True(await accounts.AnyAsync(stored => stored.Email == email));
            Assert.True(await accounts.AnyAsync(stored => stored.Email.StartsWith(email.Substring(0, 20))));
            Assert.True(await accounts.AnyAsync(stored => stored.Email.Contains(email.Substring(5, 20))));
        }

        [Fact]
        public async Task ShouldMakeChangesToOneLockedRowWaitForEachOtherAsync()
        {
            Account account = await InsertAccountAsync();

            await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ =>
            {
                await using StorageBroker storageBroker = fixture.CreateStorageBroker();
                IStorageBrokerProvider provider = fixture.CreateProvider();
                await using var transaction = await storageBroker.Database.BeginTransactionAsync();

                Account? lockedAccount =
                    await provider.SelectByIdForUpdateAsync<Account>(storageBroker, account.Id);

                lockedAccount!.Balance += 1;
                storageBroker.Update(lockedAccount);
                await storageBroker.SaveChangesAsync();
                await transaction.CommitAsync();
            }));

            Assert.Equal(20, (await SelectAccountAsync(account.Id)).Balance);
        }

        [Fact]
        public async Task ShouldSelectNothingForUpdateWhenRowIsMissingAsync()
        {
            await using StorageBroker storageBroker = fixture.CreateStorageBroker();
            await using var transaction = await storageBroker.Database.BeginTransactionAsync();

            Assert.Null(await fixture.CreateProvider()
                .SelectByIdForUpdateAsync<Account>(storageBroker, Guid.NewGuid()));
        }

        [Fact]
        public async Task ShouldGiveNamedLockToOneTransactionAtATimeAsync()
        {
            IStorageBrokerProvider provider = fixture.CreateProvider();
            string lockName = $"vehicle:{Guid.NewGuid()}";
            await using StorageBroker firstStorageBroker = fixture.CreateStorageBroker();
            await using StorageBroker secondStorageBroker = fixture.CreateStorageBroker();
            await using StorageBroker thirdStorageBroker = fixture.CreateStorageBroker();
            await using var firstTransaction = await firstStorageBroker.Database.BeginTransactionAsync();
            await provider.LockAsync(firstStorageBroker, lockName, TimeSpan.FromSeconds(15));

            await using (await secondStorageBroker.Database.BeginTransactionAsync())
            {
                await provider.LockAsync(secondStorageBroker, "another lock", TimeSpan.FromSeconds(1));

                await Assert.ThrowsAnyAsync<DbException>(async () =>
                    await provider.LockAsync(secondStorageBroker, lockName, TimeSpan.FromMilliseconds(200)));
            }

            await firstTransaction.CommitAsync();
            await using var thirdTransaction = await thirdStorageBroker.Database.BeginTransactionAsync();
            await provider.LockAsync(thirdStorageBroker, lockName, TimeSpan.FromSeconds(1));
        }

        [Fact]
        public async Task ShouldRefuseLocksOutsideTransactionAsync()
        {
            IStorageBrokerProvider provider = fixture.CreateProvider();
            await using StorageBroker storageBroker = fixture.CreateStorageBroker();

            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await provider.LockAsync(storageBroker, "lock", TimeSpan.FromSeconds(1)));

            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await provider.SelectByIdForUpdateAsync<Account>(storageBroker, Guid.NewGuid()));
        }

        [Fact]
        public async Task ShouldRetryOnlyWhenAskedAsync()
        {
            await using StorageBroker storageBroker = fixture.CreateStorageBroker();
            await using StorageBroker retryingStorageBroker = fixture.CreateStorageBroker(enableRetryOnFailure: true);

            Assert.False(storageBroker.Database.CreateExecutionStrategy().RetriesOnFailure);
            Assert.True(retryingStorageBroker.Database.CreateExecutionStrategy().RetriesOnFailure);
            Account account = CreateAccount();
            retryingStorageBroker.Add(account);
            await retryingStorageBroker.SaveChangesAsync();
            Assert.NotNull((await SelectAccountAsync(account.Id)).RowVersion);
        }

        [Fact]
        public async Task ShouldTreatTwoEmptyValuesAsTheSameWhenFilterIsNullAsync()
        {
            var firstSlot = new Slot { Id = Guid.NewGuid(), Day = 1, TenantId = null };
            var secondSlot = new Slot { Id = Guid.NewGuid(), Day = 1, TenantId = null };
            await SaveAsync(storageBroker => storageBroker.Add(firstSlot));

            await Assert.ThrowsAsync<DuplicateKeyWithUniqueIndexException>(() =>
                SaveAsync(storageBroker => storageBroker.Add(secondSlot)));
        }
    }
}
