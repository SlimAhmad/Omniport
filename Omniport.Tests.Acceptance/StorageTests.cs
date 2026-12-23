using System.Data.Common;
using EFxceptions.Models.Exceptions;
using Microsoft.EntityFrameworkCore;
using Omniport.Tests.Acceptance.Brokers;
using Omniport.Tests.Acceptance.Fixtures;
using Omniport.Tests.Acceptance.Models;

namespace Omniport.Tests.Acceptance
{
    // Every test here runs unchanged against each relational provider: that is Omniport's promise.
    public abstract class StorageTests
    {
        private readonly IStorageFixture fixture;

        protected StorageTests(IStorageFixture fixture) =>
            this.fixture = fixture;

        [Fact]
        public async Task ShouldInsertAndSelectPlotAsync()
        {
            Plot inputPlot = CreateRandomPlot();

            await InsertPlotAsync(inputPlot);
            Plot actualPlot = await SelectPlotAsync(inputPlot.Id);

            Assert.Equal(inputPlot.Name, actualPlot.Name);
            Assert.Equal(inputPlot.TenantId, actualPlot.TenantId);
        }

        [Fact]
        public async Task ShouldThrowDuplicateKeyExceptionOnInsertIfIdAlreadyExistsAsync()
        {
            Plot existingPlot = await InsertPlotAsync(CreateRandomPlot());
            Plot duplicatePlot = CreateRandomPlot();
            duplicatePlot.Id = existingPlot.Id;

            await Assert.ThrowsAsync<DuplicateKeyException>(() => InsertPlotAsync(duplicatePlot));
        }

        [Fact]
        public async Task ShouldThrowDuplicateKeyWithUniqueIndexExceptionOnInsertIfNameAlreadyExistsAsync()
        {
            Plot existingPlot = await InsertPlotAsync(CreateRandomPlot());
            Plot duplicatePlot = CreateRandomPlot();
            duplicatePlot.Name = existingPlot.Name;

            await Assert.ThrowsAsync<DuplicateKeyWithUniqueIndexException>(() =>
                InsertPlotAsync(duplicatePlot));
        }

        [Fact]
        public async Task ShouldThrowForeignKeyConstraintConflictExceptionOnInsertIfPlotDoesNotExistAsync()
        {
            await using StorageBroker storageBroker = this.fixture.CreateStorageBroker();
            storageBroker.PlotNotes.Add(new PlotNote { Id = Guid.NewGuid(), PlotId = Guid.NewGuid() });

            await Assert.ThrowsAsync<ForeignKeyConstraintConflictException>(() =>
                storageBroker.SaveChangesAsync());
        }

        [Fact]
        public async Task ShouldThrowConcurrencyExceptionOnUpdateIfPlotChangedSinceItWasReadAsync()
        {
            Plot plot = await InsertPlotAsync(CreateRandomPlot());
            Plot firstCopy = await SelectPlotAsync(plot.Id);
            Plot secondCopy = await SelectPlotAsync(plot.Id);
            firstCopy.Name = CreateRandomName();
            secondCopy.Name = CreateRandomName();

            await UpdatePlotAsync(firstCopy);

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => UpdatePlotAsync(secondCopy));
            Plot storedPlot = await SelectPlotAsync(plot.Id);
            Assert.Equal(firstCopy.Name, storedPlot.Name);
        }

        [Fact]
        public async Task ShouldThrowConcurrencyExceptionOnUpdateIfPlotChangedInBulkSinceItWasReadAsync()
        {
            Plot plot = await InsertPlotAsync(CreateRandomPlot());
            string bulkName = CreateRandomName();

            await using (StorageBroker storageBroker = this.fixture.CreateStorageBroker())
            {
                await storageBroker.Plots.Where(storedPlot => storedPlot.Id == plot.Id)
                    .ExecuteUpdateAsync(setters =>
                        setters.SetProperty(storedPlot => storedPlot.Name, bulkName));
            }

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => UpdatePlotAsync(plot));
            Plot actualPlot = await SelectPlotAsync(plot.Id);
            Assert.Equal(bulkName, actualPlot.Name);
        }

        [Fact]
        public async Task ShouldSelectPlotByOwnerEmailInAnotherCaseAsync()
        {
            Plot plot = await InsertPlotAsync(CreateRandomPlot());
            string otherCaseEmail = plot.OwnerEmail.ToUpperInvariant();
            await using StorageBroker storageBroker = this.fixture.CreateStorageBroker();

            Plot? actualPlot = await storageBroker.Plots
                .SingleOrDefaultAsync(storedPlot => storedPlot.OwnerEmail == otherCaseEmail);

            Assert.Equal(plot.Id, actualPlot?.Id);
        }

        [Fact]
        public async Task ShouldThrowDuplicateKeyWithUniqueIndexExceptionIfOwnerEmailExistsInAnotherCaseAsync()
        {
            Plot existingPlot = await InsertPlotAsync(CreateRandomPlot());
            Plot duplicatePlot = CreateRandomPlot();
            duplicatePlot.OwnerEmail = existingPlot.OwnerEmail.ToUpperInvariant();

            await Assert.ThrowsAsync<DuplicateKeyWithUniqueIndexException>(() =>
                InsertPlotAsync(duplicatePlot));
        }

        [Fact]
        public async Task ShouldUpdateSamePlotTwiceWithoutReadingItAgainAsync()
        {
            Plot plot = await InsertPlotAsync(CreateRandomPlot());

            await UpdatePlotAsync(plot);
            plot.Name = CreateRandomName();
            await UpdatePlotAsync(plot);

            Plot storedPlot = await SelectPlotAsync(plot.Id);
            Assert.Equal(plot.Name, storedPlot.Name);
        }

        [Fact]
        public async Task ShouldUpdatePlotAfterAFailedUpdateAsync()
        {
            Plot otherPlot = await InsertPlotAsync(CreateRandomPlot());
            Plot plot = await InsertPlotAsync(CreateRandomPlot());
            plot.Name = otherPlot.Name;

            await Assert.ThrowsAsync<DuplicateKeyWithUniqueIndexException>(() => UpdatePlotAsync(plot));
            plot.Name = CreateRandomName();
            await UpdatePlotAsync(plot);

            Plot storedPlot = await SelectPlotAsync(plot.Id);
            Assert.Equal(plot.Name, storedPlot.Name);
        }

        [Fact]
        public async Task ShouldTreatEmptyValuesAsEqualIfIndexHasNoFilterAsync()
        {
            Plot existingPlot = await InsertPlotAsync(CreateRandomPlot());
            Plot duplicatePlot = CreateRandomPlot();
            duplicatePlot.TenantId = existingPlot.TenantId;

            await Assert.ThrowsAsync<DuplicateKeyWithUniqueIndexException>(() =>
                InsertPlotAsync(duplicatePlot));
        }

        [Fact]
        public async Task ShouldAllowRepeatedEmptyValuesIfIndexIsLeftToItsDefaultAsync()
        {
            Plot firstPlot = CreateRandomPlot();
            Plot secondPlot = CreateRandomPlot();

            await InsertPlotAsync(firstPlot);
            await InsertPlotAsync(secondPlot);

            Plot storedPlot = await SelectPlotAsync(secondPlot.Id);
            Assert.Null(storedPlot.OwnerId);
        }

        [Fact]
        public async Task ShouldApplyFilterOnBooleanColumnAsync()
        {
            Plot mainPlot = CreateRandomPlot();
            mainPlot.IsMain = true;
            mainPlot.EstateId = Guid.NewGuid();
            Plot ordinaryPlot = CreateRandomPlot();
            ordinaryPlot.TenantId = mainPlot.TenantId;
            ordinaryPlot.EstateId = Guid.NewGuid();
            Plot secondMainPlot = CreateRandomPlot();
            secondMainPlot.TenantId = mainPlot.TenantId;
            secondMainPlot.EstateId = Guid.NewGuid();
            secondMainPlot.IsMain = true;

            await InsertPlotAsync(mainPlot);
            await InsertPlotAsync(ordinaryPlot);

            await Assert.ThrowsAsync<DuplicateKeyWithUniqueIndexException>(() =>
                InsertPlotAsync(secondMainPlot));
        }

        [Fact]
        public async Task ShouldSaveAndQueryDatesWithAnyOffsetAsync()
        {
            Plot inputPlot = CreateRandomPlot();

            inputPlot.UpdatedDate =
                new DateTimeOffset(2026, 12, 23, 13, 45, 10, TimeSpan.FromHours(1));

            await InsertPlotAsync(inputPlot);

            await using StorageBroker storageBroker = this.fixture.CreateStorageBroker();
            DateTimeOffset searchedDate = inputPlot.UpdatedDate;

            Plot actualPlot = await storageBroker.Plots.SingleAsync(plot =>
                plot.Id == inputPlot.Id && plot.UpdatedDate == searchedDate);

            Assert.Equal(inputPlot.UpdatedDate, actualPlot.UpdatedDate);
        }

        [Fact]
        public async Task ShouldReturnDatesAsStoredOnInsertAndUpdateAsync()
        {
            Plot inputPlot = CreateRandomPlot();
            inputPlot.UpdatedDate = new DateTimeOffset(ticks: 639000000000001237, TimeSpan.Zero);

            Plot insertedPlot = await InsertPlotAsync(inputPlot);
            Plot plotAfterInsert = await SelectPlotAsync(inputPlot.Id);
            Assert.Equal(plotAfterInsert.UpdatedDate, insertedPlot.UpdatedDate);

            insertedPlot.UpdatedDate = new DateTimeOffset(ticks: 639000000000005679, TimeSpan.Zero);
            Plot updatedPlot = await UpdatePlotAsync(insertedPlot);
            Plot plotAfterUpdate = await SelectPlotAsync(inputPlot.Id);
            Assert.Equal(plotAfterUpdate.UpdatedDate, updatedPlot.UpdatedDate);
        }

        [Fact]
        public async Task ShouldThrowDbExceptionOnSelectIfDatabaseIsUnreachableAsync()
        {
            IStorageBrokerProvider provider =
                this.fixture.CreateUnreachableProvider(isRetryOnFailureEnabled: false);

            await using var storageBroker = new StorageBroker(provider);

            await Assert.ThrowsAnyAsync<DbException>(() => storageBroker.Plots.ToListAsync());
        }

        [Fact]
        public async Task ShouldThrowDbExceptionOnInsertIfDatabaseIsUnreachableAsync()
        {
            IStorageBrokerProvider provider =
                this.fixture.CreateUnreachableProvider(isRetryOnFailureEnabled: false);

            await using var storageBroker = new StorageBroker(provider);

            await Assert.ThrowsAnyAsync<DbException>(async () =>
                await storageBroker.InsertPlotAsync(CreateRandomPlot()));
        }

        private async Task<Plot> InsertPlotAsync(Plot plot)
        {
            await using StorageBroker storageBroker = this.fixture.CreateStorageBroker();

            return await storageBroker.InsertPlotAsync(plot);
        }

        private async Task<Plot> UpdatePlotAsync(Plot plot)
        {
            await using StorageBroker storageBroker = this.fixture.CreateStorageBroker();

            return await storageBroker.UpdatePlotAsync(plot);
        }

        private async Task<Plot> SelectPlotAsync(Guid plotId)
        {
            await using StorageBroker storageBroker = this.fixture.CreateStorageBroker();

            return await storageBroker.SelectPlotByIdAsync(plotId);
        }

        private static string CreateRandomName() =>
            Guid.NewGuid().ToString("N");

        private static Plot CreateRandomPlot() =>
            new Plot
            {
                Id = Guid.NewGuid(),
                Name = CreateRandomName(),
                OwnerEmail = $"{CreateRandomName()}@example.com",
                TenantId = Guid.NewGuid(),
                UpdatedDate = DateTimeOffset.UtcNow
            };
    }
}
