using System.Data.Common;
using EFxceptions.Models.Exceptions;
using Microsoft.EntityFrameworkCore;
using Omniport.Tests.Acceptance.Brokers;
using Omniport.Tests.Acceptance.Models;

namespace Omniport.Tests.Acceptance
{
    // Every provider must pass the same tests: that is what makes them interchangeable.
    public abstract class StorageBrokerProviderTests
    {
        private readonly IStorageBrokerProvider storageBrokerProvider;
        private readonly IStorageBrokerProvider transactionalProvider;
        private readonly IStorageBrokerProvider unreachableProvider;

        protected StorageBrokerProviderTests(StorageServer storageServer)
        {
            this.storageBrokerProvider = storageServer.StorageBrokerProvider;
            this.transactionalProvider = storageServer.CreateTransactionalProvider();
            this.unreachableProvider = storageServer.CreateUnreachableProvider();
        }

        [Fact]
        public async Task ShouldThrowDuplicateKeyExceptionOnAddIfIdExistsAsync()
        {
            Account storedAccount = await AddAccountAsync(CreateAccount());
            Account duplicateAccount = CreateAccount();
            duplicateAccount.Id = storedAccount.Id;

            await Assert.ThrowsAsync<DuplicateKeyException>(() => AddAccountAsync(duplicateAccount));
        }

        [Fact]
        public async Task ShouldThrowDuplicateKeyWithUniqueIndexExceptionOnAddIfEmailExistsInAnotherCaseAsync()
        {
            Account storedAccount = await AddAccountAsync(CreateAccount());
            Account duplicateAccount = CreateAccount();
            duplicateAccount.Email = storedAccount.Email.ToUpperInvariant();

            await Assert.ThrowsAsync<DuplicateKeyWithUniqueIndexException>(() => AddAccountAsync(duplicateAccount));
        }

        [Fact]
        public async Task ShouldAddAccountIfTheUniqueIndexFilterLeavesItOutAsync()
        {
            Account storedAccount = await AddAccountAsync(CreateAccount());
            Account archivedAccount = CreateAccount();
            archivedAccount.Email = storedAccount.Email;
            archivedAccount.IsArchived = true;

            await AddAccountAsync(archivedAccount);
        }

        [Fact]
        public async Task ShouldThrowForeignKeyConstraintConflictExceptionOnAddIfParentIsMissingAsync()
        {
            Account orphanAccount = CreateAccount();
            orphanAccount.ParentId = Guid.NewGuid();

            await Assert.ThrowsAsync<ForeignKeyConstraintConflictException>(() => AddAccountAsync(orphanAccount));
        }

        [Fact]
        public async Task ShouldRejectStaleUpdateAsync()
        {
            Account storedAccount = await AddAccountAsync(CreateAccount());
            Account firstCopy = await RetrieveAccountAsync(storedAccount.Id);
            Account staleCopy = await RetrieveAccountAsync(storedAccount.Id);
            firstCopy.Balance -= 60;
            staleCopy.Balance -= 50;

            await ModifyAccountAsync(firstCopy);

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ModifyAccountAsync(staleCopy));
            Account actualAccount = await RetrieveAccountAsync(storedAccount.Id);
            Assert.Equal(firstCopy.Balance, actualAccount.Balance);
        }

        [Fact]
        public async Task ShouldModifyAgainWithTheReturnedRowVersionAsync()
        {
            Account account = await AddAccountAsync(CreateAccount());
            account.Balance = 10;
            await ModifyAccountAsync(account);
            account.Balance = 20;
            await ModifyAccountAsync(account);

            Account actualAccount = await RetrieveAccountAsync(account.Id);
            Assert.Equal(20, actualAccount.Balance);
        }

        [Fact]
        public async Task ShouldFindEmailInAnotherCaseAsync()
        {
            Account storedAccount = await AddAccountAsync(CreateAccount());
            string otherCaseEmail = storedAccount.Email.ToUpperInvariant();
            await using AccountStorageBroker storageBroker = CreateStorageBroker();

            Account actualAccount = await storageBroker.Accounts
                .SingleAsync(account => account.Email == otherCaseEmail);

            Assert.Equal(storedAccount.Id, actualAccount.Id);
        }

        [Fact]
        public async Task ShouldKeepTheInstantOfADateWithAnOffsetAsync()
        {
            Account account = CreateAccount();
            account.CreatedDate = new DateTimeOffset(2026, 12, 23, 13, 45, 0, TimeSpan.FromHours(1));
            await AddAccountAsync(account);

            Account actualAccount = await RetrieveAccountAsync(account.Id);
            Assert.Equal(account.CreatedDate.UtcDateTime, actualAccount.CreatedDate.UtcDateTime);
        }

        [Fact]
        public async Task ShouldReturnDatesAsStoredAsync()
        {
            Account account = CreateAccount();
            account.CreatedDate = new DateTimeOffset(2026, 12, 23, 13, 45, 0, TimeSpan.Zero).AddTicks(1234567);
            account.VerifiedDate = account.CreatedDate.UtcDateTime;

            Account returnedAccount = await AddAccountAsync(account);

            Account storedAccount = await RetrieveAccountAsync(account.Id);
            Assert.Equal(storedAccount.CreatedDate, returnedAccount.CreatedDate);
            Assert.Equal(storedAccount.VerifiedDate, returnedAccount.VerifiedDate);
        }

        [Fact]
        public async Task ShouldRejectStaleUpdateAfterABulkUpdateAsync()
        {
            Account account = await AddAccountAsync(CreateAccount());

            await using (AccountStorageBroker storageBroker = CreateStorageBroker())
            {
                await storageBroker.Accounts.Where(storedAccount => storedAccount.Id == account.Id)
                    .ExecuteUpdateAsync(setters =>
                        setters.SetProperty(storedAccount => storedAccount.Balance, 40));
            }

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ModifyAccountAsync(account));
        }

        [Fact]
        public async Task ShouldModifyAfterAFailedModifyAsync()
        {
            Account otherAccount = await AddAccountAsync(CreateAccount());
            Account account = await AddAccountAsync(CreateAccount());
            string validEmail = account.Email;
            account.Email = otherAccount.Email;

            await Assert.ThrowsAsync<DuplicateKeyWithUniqueIndexException>(() => ModifyAccountAsync(account));
            account.Email = validEmail;
            account.Balance = 30;
            await ModifyAccountAsync(account);

            Account actualAccount = await RetrieveAccountAsync(account.Id);
            Assert.Equal(30, actualAccount.Balance);
        }

        [Fact]
        public async Task ShouldTreatEmptyValuesAsEqualIfTheIndexFilterIsRemovedAsync()
        {
            Account storedAccount = await AddAccountAsync(CreateAccount());
            Account duplicateAccount = CreateAccount();
            duplicateAccount.TenantId = storedAccount.TenantId;

            await Assert.ThrowsAsync<DuplicateKeyWithUniqueIndexException>(() => AddAccountAsync(duplicateAccount));
        }

        [Fact]
        public async Task ShouldAllowRepeatedEmptyValuesIfTheIndexIsLeftToItsDefaultAsync()
        {
            await AddAccountAsync(CreateAccount());
            Account secondAccount = await AddAccountAsync(CreateAccount());

            Account actualAccount = await RetrieveAccountAsync(secondAccount.Id);
            Assert.Null(actualAccount.OwnerId);
        }

        [Fact]
        public async Task ShouldThrowDbExceptionOnRetrieveIfTheDatabaseIsUnreachableAsync()
        {
            await using var storageBroker = new AccountStorageBroker(this.unreachableProvider);

            await Assert.ThrowsAnyAsync<DbException>(() => storageBroker.Accounts.ToListAsync());
        }

        [Fact]
        public async Task ShouldThrowDbExceptionOnAddIfTheDatabaseIsUnreachableAsync()
        {
            await using var storageBroker = new AccountStorageBroker(this.unreachableProvider);
            storageBroker.Accounts.Add(CreateAccount());

            await Assert.ThrowsAnyAsync<DbException>(() => storageBroker.SaveChangesAsync());
        }

        [Fact]
        public async Task ShouldThrowForeignKeyConstraintConflictExceptionOnRemoveIfAccountIsInUseAsync()
        {
            Account parentAccount = await AddAccountAsync(CreateAccount());
            Account childAccount = CreateAccount();
            childAccount.ParentId = parentAccount.Id;
            await AddAccountAsync(childAccount);
            await using AccountStorageBroker storageBroker = CreateStorageBroker();
            storageBroker.Accounts.Remove(parentAccount);

            await Assert.ThrowsAsync<ForeignKeyConstraintConflictException>(() => storageBroker.SaveChangesAsync());
        }

        [Fact]
        public async Task ShouldMakeChangesToOneLockedRowWaitForEachOtherAsync()
        {
            Account account = await AddAccountAsync(CreateAccount());

            await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ =>
            {
                await using AccountStorageBroker storageBroker = CreateTransactionalStorageBroker();
                await using var transaction = await storageBroker.Database.BeginTransactionAsync();

                Account? lockedAccount = await this.storageBrokerProvider
                    .SelectByIdForUpdateAsync<Account>(storageBroker, account.Id);

                lockedAccount!.Balance += 1;
                storageBroker.Accounts.Update(lockedAccount);
                await storageBroker.SaveChangesAsync();
                await transaction.CommitAsync();
            }));

            Account actualAccount = await RetrieveAccountAsync(account.Id);
            Assert.Equal(account.Balance + 20, actualAccount.Balance);
        }

        [Fact]
        public async Task ShouldSelectNothingForUpdateIfRowIsMissingAsync()
        {
            await using AccountStorageBroker storageBroker = CreateTransactionalStorageBroker();
            await using var transaction = await storageBroker.Database.BeginTransactionAsync();

            Assert.Null(await this.storageBrokerProvider
                .SelectByIdForUpdateAsync<Account>(storageBroker, Guid.NewGuid()));
        }

        [Fact]
        public async Task ShouldGiveNamedLockToOneTransactionAtATimeAsync()
        {
            string lockName = $"vehicle:{Guid.NewGuid()}";
            await using AccountStorageBroker firstStorageBroker = CreateTransactionalStorageBroker();
            await using AccountStorageBroker secondStorageBroker = CreateTransactionalStorageBroker();
            await using AccountStorageBroker thirdStorageBroker = CreateTransactionalStorageBroker();
            await using var firstTransaction = await firstStorageBroker.Database.BeginTransactionAsync();
            await this.storageBrokerProvider.LockAsync(firstStorageBroker, lockName, TimeSpan.FromSeconds(15));

            await using (await secondStorageBroker.Database.BeginTransactionAsync())
            {
                await this.storageBrokerProvider.LockAsync(
                    secondStorageBroker, "another lock", TimeSpan.FromSeconds(1));

                await Assert.ThrowsAnyAsync<DbException>(async () =>
                    await this.storageBrokerProvider.LockAsync(
                        secondStorageBroker, lockName, TimeSpan.FromMilliseconds(200)));
            }

            await firstTransaction.CommitAsync();
            await using var thirdTransaction = await thirdStorageBroker.Database.BeginTransactionAsync();
            await this.storageBrokerProvider.LockAsync(thirdStorageBroker, lockName, TimeSpan.FromSeconds(1));
        }

        [Fact]
        public async Task ShouldRefuseLocksOutsideATransactionAsync()
        {
            await using AccountStorageBroker storageBroker = CreateTransactionalStorageBroker();

            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await this.storageBrokerProvider.LockAsync(storageBroker, "lock", TimeSpan.FromSeconds(1)));

            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await this.storageBrokerProvider.SelectByIdForUpdateAsync<Account>(storageBroker, Guid.NewGuid()));
        }

        private AccountStorageBroker CreateStorageBroker() =>
            new(this.storageBrokerProvider);

        // EF Core does not combine retry with transactions that a service begins itself.
        private AccountStorageBroker CreateTransactionalStorageBroker() =>
            new(this.transactionalProvider);

        private async Task<Account> AddAccountAsync(Account account)
        {
            await using AccountStorageBroker storageBroker = CreateStorageBroker();
            storageBroker.Accounts.Add(account);
            await storageBroker.SaveChangesAsync();

            return account;
        }

        private async Task ModifyAccountAsync(Account account)
        {
            await using AccountStorageBroker storageBroker = CreateStorageBroker();
            storageBroker.Accounts.Update(account);
            await storageBroker.SaveChangesAsync();
        }

        private async Task<Account> RetrieveAccountAsync(Guid accountId)
        {
            await using AccountStorageBroker storageBroker = CreateStorageBroker();

            return await storageBroker.Accounts
                .AsNoTracking()
                .SingleAsync(account => account.Id == accountId);
        }

        private static Account CreateAccount() =>
            new()
            {
                Id = Guid.NewGuid(),
                Email = $"ada.{Guid.NewGuid():N}@example.com",
                Balance = 100,
                TenantId = Guid.NewGuid(),
                VerifiedDate = DateTime.UtcNow,
                CreatedDate = DateTimeOffset.UtcNow
            };
    }
}
