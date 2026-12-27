using FileProcessor.File.DomainEvents;
using FileProcessor.FileImportLog.DomainEvents;
using Microsoft.EntityFrameworkCore;
using TransactionProcessing.Shared.DomainDrivenDesign.EventSourcing;
using TransactionProcessing.Shared.EntityFramework;
using TransactionProcessing.Shared.Logger;
using TransactionProcessing.UnionResults;
using TransactionProcessing.UnionResults;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using TransactionProcessing.Shared.Serialisation;
using TransactionProcessor.Database.Contexts;
using TransactionProcessor.Database.Entities;
using TransactionProcessor.Database.ViewEntities;
using TransactionProcessor.DomainEvents;
using TransactionProcessor.Models.Contract;
using TransactionProcessor.Models.Estate;
using TransactionProcessor.Models.Settlement;
using TransactionProcessor.Repository;
using MerchantScheduleModel = TransactionProcessor.Models.MerchantSchedule.MerchantSchedule;
using static TransactionProcessor.DomainEvents.MerchantDomainEvents;
using static TransactionProcessor.DomainEvents.MerchantStatementDomainEvents;
using Contract = TransactionProcessor.Database.Entities.Contract;
using ContractModel = TransactionProcessor.Models.Contract.Contract;
using ContractProductTransactionFee = TransactionProcessor.Database.Entities.ContractProductTransactionFee;
using Estate = TransactionProcessor.Database.Entities.Estate;
using File = TransactionProcessor.Database.Entities.File;
using MerchantModel = TransactionProcessor.Models.Merchant.Merchant;
using Operator = TransactionProcessor.Database.Entities.Operator;

namespace TransactionProcessor.Repository {
    public interface ITransactionProcessorReadModelRepository {

        Task<Result<MerchantModel>> GetMerchantFromReference(Guid estateId,
                                                             String reference,
                                                             CancellationToken cancellationToken);
        Task<Result> UpdateOperator(OperatorDomainEvents.OperatorNameUpdatedEvent domainEvent,
                                    CancellationToken cancellationToken);

        Task<Result> UpdateOperator(OperatorDomainEvents.OperatorRequireCustomMerchantNumberChangedEvent domainEvent,
                                    CancellationToken cancellationToken);

        Task<Result> UpdateOperator(OperatorDomainEvents.OperatorRequireCustomTerminalNumberChangedEvent domainEvent,
                                    CancellationToken cancellationToken);

        Task<Result> AddOperator(OperatorDomainEvents.OperatorCreatedEvent domainEvent,
                                 CancellationToken cancellationToken);

        Task<Result> AddContract(ContractDomainEvents.ContractCreatedEvent domainEvent,
                                 CancellationToken cancellationToken);

        Task<Result> AddContractProduct(ContractDomainEvents.VariableValueProductAddedToContractEvent domainEvent,
                                        CancellationToken cancellationToken);

        Task<Result> AddContractProduct(ContractDomainEvents.FixedValueProductAddedToContractEvent domainEvent,
                                        CancellationToken cancellationToken);

        Task<Result> AddContractProductTransactionFee(ContractDomainEvents.TransactionFeeForProductAddedToContractEvent domainEvent,
                                                      CancellationToken cancellationToken);

        Task<Result> AddContractToMerchant(ContractAddedToMerchantEvent domainEvent,
                                           CancellationToken cancellationToken);

        Task<Result> AddEstate(EstateDomainEvents.EstateCreatedEvent domainEvent,
                               CancellationToken cancellationToken);

        Task<Result> AddEstateSecurityUser(EstateDomainEvents.SecurityUserAddedToEstateEvent domainEvent,
                                           CancellationToken cancellationToken);

        Task<Result> AddFile(FileCreatedEvent domainEvent,
                             CancellationToken cancellationToken);

        Task<Result> AddFileImportLog(ImportLogCreatedEvent domainEvent,
                                      CancellationToken cancellationToken);

        Task<Result> AddFileLineToFile(FileLineAddedEvent domainEvent,
                                       CancellationToken cancellationToken);

        Task<Result> AddFileToImportLog(FileAddedToImportLogEvent domainEvent,
                                        CancellationToken cancellationToken);

        Task<Result> AddMerchant(MerchantDomainEvents.MerchantCreatedEvent domainEvent,
                                 CancellationToken cancellationToken);

        Task<Result> AddMerchantSchedule(MerchantScheduleDomainEvents.MerchantScheduleCreatedEvent domainEvent,
                                         CancellationToken cancellationToken);

        Task<Result> UpdateMerchant(MerchantDomainEvents.MerchantNameUpdatedEvent domainEvent,
                                    CancellationToken cancellationToken);

        Task<Result> AddMerchantAddress(MerchantDomainEvents.AddressAddedEvent domainEvent,
                                        CancellationToken cancellationToken);

        Task<Result> AddMerchantContact(MerchantDomainEvents.ContactAddedEvent domainEvent,
                                        CancellationToken cancellationToken);

        Task<Result> AddMerchantDevice(MerchantDomainEvents.DeviceAddedToMerchantEvent domainEvent,
                                       CancellationToken cancellationToken);

        Task<Result> SwapMerchantDevice(MerchantDomainEvents.DeviceSwappedForMerchantEvent domainEvent,
                                        CancellationToken cancellationToken);

        Task<Result> AddMerchantOperator(MerchantDomainEvents.OperatorAssignedToMerchantEvent domainEvent,
                                         CancellationToken cancellationToken);

        Task<Result> AddMerchantSecurityUser(MerchantDomainEvents.SecurityUserAddedToMerchantEvent domainEvent,
                                             CancellationToken cancellationToken);

        Task<Result> AddPendingMerchantFeeToSettlement(SettlementDomainEvents.MerchantFeeAddedPendingSettlementEvent domainEvent,
                                                       CancellationToken cancellationToken);

        Task<Result> AddProductDetailsToTransaction(TransactionDomainEvents.ProductDetailsAddedToTransactionEvent domainEvent,
                                                    CancellationToken cancellationToken);

        Task<Result> AddSettledMerchantFeeToSettlement(TransactionDomainEvents.SettledMerchantFeeAddedToTransactionEvent domainEvent,
                                                       CancellationToken cancellationToken);

        Task<Result> AddSourceDetailsToTransaction(TransactionDomainEvents.TransactionSourceAddedToTransactionEvent domainEvent,
                                                   CancellationToken cancellationToken);

        Task<Result> CompleteReconciliation(ReconciliationDomainEvents.ReconciliationHasCompletedEvent domainEvent,
                                            CancellationToken cancellationToken);

        Task<Result> CompleteTransaction(TransactionDomainEvents.TransactionHasBeenCompletedEvent domainEvent,
                                         CancellationToken cancellationToken);

        Task<Result> CreateFloat(FloatDomainEvents.FloatCreatedEvent domainEvent,
                                 CancellationToken cancellationToken);

        Task<Result> CreateFloat(FloatDomainEvents.FloatCreatedForContractProductEvent domainEvent,
                                 CancellationToken cancellationToken);

        Task<Result> CreateFloatActivity(FloatDomainEvents.FloatCreditPurchasedEvent domainEvent,
                                         CancellationToken cancellationToken);

        Task<Result> CreateFloatActivity(FloatDomainEvents.FloatDecreasedByTransactionEvent domainEvent,
                                         CancellationToken cancellationToken);

        Task<Result> CreateReadModel(EstateDomainEvents.EstateCreatedEvent domainEvent,
                                     CancellationToken cancellationToken);

        Task<Result> CreateSettlement(SettlementDomainEvents.SettlementCreatedForDateEvent domainEvent,
                                      CancellationToken cancellationToken);

        Task<Result> CreateStatement(StatementCreatedEvent domainEvent,
                                     CancellationToken cancellationToken);

        Task<Result> DisableContractProductTransactionFee(ContractDomainEvents.TransactionFeeForProductDisabledEvent domainEvent,
                                                          CancellationToken cancellationToken);

        Task<Result> MarkMerchantFeeAsSettled(SettlementDomainEvents.MerchantFeeSettledEvent domainEvent,
                                              CancellationToken cancellationToken);

        Task<Result> MarkSettlementAsCompleted(SettlementDomainEvents.SettlementCompletedEvent domainEvent,
                                               CancellationToken cancellationToken);

        Task<Result> MarkSettlementAsProcessingStarted(SettlementDomainEvents.SettlementProcessingStartedEvent domainEvent,
                                                       CancellationToken cancellationToken);

        Task<Result> MarkStatementAsGenerated(StatementGeneratedEvent domainEvent,
                                              CancellationToken cancellationToken);

        Task<Result> RecordTransactionAdditionalRequestData(TransactionDomainEvents.AdditionalRequestDataRecordedEvent domainEvent,
                                                            CancellationToken cancellationToken);

        Task<Result> RecordTransactionAdditionalResponseData(TransactionDomainEvents.AdditionalResponseDataRecordedEvent domainEvent,
                                                             CancellationToken cancellationToken);

        Task<Result> SetTransactionAmount(TransactionDomainEvents.AdditionalRequestDataRecordedEvent domainEvent,
                                          CancellationToken cancellationToken);

        Task<Result> StartReconciliation(ReconciliationDomainEvents.ReconciliationHasStartedEvent domainEvent,
                                         CancellationToken cancellationToken);

        Task<Result> StartTransaction(TransactionDomainEvents.TransactionHasStartedEvent domainEvent,
                                      CancellationToken cancellationToken);

        Task<Result> UpdateEstate(EstateDomainEvents.EstateReferenceAllocatedEvent domainEvent,
                                  CancellationToken cancellationToken);

        Task<Result> UpdateFileAsComplete(FileProcessingCompletedEvent domainEvent,
                                          CancellationToken cancellationToken);

        Task<Result> UpdateFileLine(FileLineProcessingSuccessfulEvent domainEvent,
                                    CancellationToken cancellationToken);
        
        Task<Result> UpdateFileLine(FileLineTransactionDispatchFailedEvent domainEvent,
                                    CancellationToken cancellationToken);

        Task<Result> UpdateFileLine(FileLineProcessingFailedEvent domainEvent,
                                    CancellationToken cancellationToken);

        Task<Result> UpdateFileLine(FileLineProcessingIgnoredEvent domainEvent,
                                    CancellationToken cancellationToken);

        Task<Result> UpdateFileLine(DuplicateFileLineAddedEvent domainEvent,
                                    CancellationToken cancellationToken);

        Task<Result> UpdateMerchant(MerchantDomainEvents.MerchantReferenceAllocatedEvent domainEvent,
                                    CancellationToken cancellationToken);

        Task<Result> UpdateMerchant(StatementGeneratedEvent domainEvent,
                                    CancellationToken cancellationToken);

        Task<Result> UpdateMerchant(MerchantDomainEvents.SettlementScheduleChangedEvent domainEvent,
                                    CancellationToken cancellationToken);

        Task<Result> UpdateMerchant(TransactionDomainEvents.TransactionHasBeenCompletedEvent domainEvent,
                                    CancellationToken cancellationToken);

        Task<Result> UpdateReconciliationOverallTotals(ReconciliationDomainEvents.OverallTotalsRecordedEvent domainEvent,
                                                       CancellationToken cancellationToken);

        Task<Result> UpdateReconciliationStatus(ReconciliationDomainEvents.ReconciliationHasBeenLocallyAuthorisedEvent domainEvent,
                                                CancellationToken cancellationToken);

        Task<Result> UpdateReconciliationStatus(ReconciliationDomainEvents.ReconciliationHasBeenLocallyDeclinedEvent domainEvent,
                                                CancellationToken cancellationToken);

        Task<Result> UpdateTransactionAuthorisation(TransactionDomainEvents.TransactionHasBeenLocallyAuthorisedEvent domainEvent,
                                                    CancellationToken cancellationToken);

        Task<Result> UpdateTransactionAuthorisation(TransactionDomainEvents.TransactionHasBeenLocallyDeclinedEvent domainEvent,
                                                    CancellationToken cancellationToken);

        Task<Result> UpdateTransactionAuthorisation(TransactionDomainEvents.TransactionAuthorisedByOperatorEvent domainEvent,
                                                    CancellationToken cancellationToken);

        Task<Result> UpdateTransactionAuthorisation(TransactionDomainEvents.TransactionDeclinedByOperatorEvent domainEvent,
                                                    CancellationToken cancellationToken);

        Task<Result> RemoveOperatorFromMerchant(MerchantDomainEvents.OperatorRemovedFromMerchantEvent domainEvent,
                                                CancellationToken cancellationToken);

        Task<Result> RemoveContractFromMerchant(MerchantDomainEvents.ContractRemovedFromMerchantEvent domainEvent,
                                                CancellationToken cancellationToken);

        Task<Result> UpdateMerchantAddress(MerchantDomainEvents.MerchantAddressLine1UpdatedEvent domainEvent,
                                           CancellationToken cancellationToken);

        Task<Result> UpdateMerchantAddress(MerchantDomainEvents.MerchantAddressLine2UpdatedEvent domainEvent,
                                           CancellationToken cancellationToken);

        Task<Result> UpdateMerchantAddress(MerchantDomainEvents.MerchantAddressLine3UpdatedEvent domainEvent,
                                           CancellationToken cancellationToken);

        Task<Result> UpdateMerchantAddress(MerchantDomainEvents.MerchantAddressLine4UpdatedEvent domainEvent,
                                           CancellationToken cancellationToken);

        Task<Result> UpdateMerchantAddress(MerchantDomainEvents.MerchantCountyUpdatedEvent domainEvent,
                                           CancellationToken cancellationToken);

        Task<Result> UpdateMerchantAddress(MerchantDomainEvents.MerchantRegionUpdatedEvent domainEvent,
                                           CancellationToken cancellationToken);

        Task<Result> UpdateMerchantAddress(MerchantDomainEvents.MerchantTownUpdatedEvent domainEvent,
                                           CancellationToken cancellationToken);

        Task<Result> UpdateMerchantAddress(MerchantDomainEvents.MerchantPostalCodeUpdatedEvent domainEvent,
                                           CancellationToken cancellationToken);

        Task<Result> UpdateMerchantContact(MerchantDomainEvents.MerchantContactNameUpdatedEvent domainEvent,
                                           CancellationToken cancellationToken);

        Task<Result> UpdateMerchantContact(MerchantDomainEvents.MerchantContactEmailAddressUpdatedEvent domainEvent,
                                           CancellationToken cancellationToken);

        Task<Result> UpdateMerchantContact(MerchantDomainEvents.MerchantContactPhoneNumberUpdatedEvent domainEvent,
                                           CancellationToken cancellationToken);
        
        Task<Result> UpdateMerchantOpeningHours(MerchantDomainEvents.MerchantOpeningHoursUpdatedEvent domainEvent,
                                            CancellationToken cancellationToken);

        Task<Result> UpdateMerchantSchedule(MerchantScheduleDomainEvents.MerchantScheduleMonthUpdatedEvent domainEvent,
                                            CancellationToken cancellationToken);

        Task<Result<Models.Estate.Estate>> GetEstate(Guid estateId,
                                              CancellationToken cancellationToken);

        Task<Result<List<Models.Operator.Operator>>> GetOperators(Guid estateId,
                                                                  CancellationToken cancellationToken);
        Task<Result<List<ContractModel>>> GetContracts(Guid estateId,
                                                  CancellationToken cancellationToken);

        Task<Result<List<ContractModel>>> GetMerchantContracts(Guid estateId,
                                                               Guid merchantId,
                                                               CancellationToken cancellationToken);

        Task<Result<List<MerchantModel>>> GetMerchants(Guid estateId,
                                                        CancellationToken cancellationToken);

        Task<Result<MerchantModel>> GetMerchant(Guid estateId, Guid merchantId,
                                                CancellationToken cancellationToken);

        Task<Result<MerchantScheduleModel>> GetMerchantSchedule(Guid estateId,
                                                                Guid merchantId,
                                                                Int32 year,
                                                                CancellationToken cancellationToken);

        Task<Result<SettlementModel>> GetSettlement(Guid estateId,
                                                    Guid merchantId,
                                                    Guid settlementId,
                                                    CancellationToken cancellationToken);

        Task<Result<List<SettlementModel>>> GetSettlements(Guid estateId,
                                                           Guid? merchantId,
                                                           String startDate,
                                                           String endDate,
                                                           CancellationToken cancellationToken);

        Task<Result> RecordTransactionTimings(TransactionDomainEvents.TransactionTimingsAddedToTransactionEvent domainEvent,
                                              CancellationToken cancellationToken);

        Task<Result> AddTransactionToStatement(MerchantStatementForDateDomainEvents.TransactionAddedToStatementForDateEvent domainEvent,
                                               CancellationToken cancellationToken);

        Task<Result> AddSettledFeeToStatement(MerchantStatementForDateDomainEvents.SettledFeeAddedToStatementForDateEvent domainEvent,
                                              CancellationToken cancellationToken);

        Task<Result> AddEstateOperator(EstateDomainEvents.OperatorAddedToEstateEvent de,
                                       CancellationToken cancellationToken);

        Task<Result> RemoveOperatorFromEstate(EstateDomainEvents.OperatorRemovedFromEstateEvent de,
                                              CancellationToken cancellationToken);
    }

    [ExcludeFromCodeCoverage]
    public class TransactionProcessorReadModelRepository : ITransactionProcessorReadModelRepository {
        private readonly IDbContextResolver<EstateManagementContext> Resolver;
        private readonly IDbContextFactory<EstateManagementContext> DbContextFactory;
        private static readonly String EstateManagementDatabaseName = "TransactionProcessorReadModel";

        public TransactionProcessorReadModelRepository(IDbContextResolver<EstateManagementContext> resolver) {
            this.Resolver = resolver;
        }

        public async Task<Result> UpdateMerchant(StatementGeneratedEvent domainEvent,
                                                 CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Result<Merchant> merchantResult = await context.LoadMerchant(domainEvent, cancellationToken);
            if (merchantResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(merchantResult);
            Merchant? merchant = merchantResult.Data;

            if (merchant.LastStatementGenerated > domainEvent.DateGenerated)
                return Results.Ok();

            merchant.LastStatementGenerated = domainEvent.DateGenerated;
            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result<MerchantModel>> GetMerchantFromReference(Guid estateId,
                                                                          String reference,
                                                                          CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, estateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Merchant merchant = await (from m in context.Merchants where m.Reference == reference select m).SingleOrDefaultAsync(cancellationToken);

            if (merchant == null)
                return new Error(ErrorType.NotFound, $"No merchant found with reference {reference}");

            return Results.Ok(ModelFactory.ConvertFrom(estateId, merchant));
        }

        public async Task<Result> AddMerchant(MerchantDomainEvents.MerchantCreatedEvent domainEvent,
                                              CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Merchant merchant = new Merchant
            {
                EstateId = domainEvent.EstateId,
                MerchantId = domainEvent.MerchantId,
                Name = domainEvent.MerchantName,
                CreatedDateTime = domainEvent.DateCreated,
                LastStatementGenerated = DateTime.MinValue,
                SettlementSchedule = 0
            };

            await context.Merchants.AddAsync(merchant, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddMerchantSchedule(MerchantScheduleDomainEvents.MerchantScheduleCreatedEvent domainEvent,
                                                      CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            MerchantSchedule merchantSchedule = new()
            {
                MerchantScheduleId = domainEvent.MerchantScheduleId,
                EstateId = domainEvent.EstateId,
                MerchantId = domainEvent.MerchantId,
                Year = domainEvent.Year
            };

            await context.MerchantSchedules.AddAsync(merchantSchedule, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> UpdateMerchant(MerchantNameUpdatedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Result<Merchant> merchantResult = await context.LoadMerchant(domainEvent, cancellationToken);
            if (merchantResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(merchantResult);
            var merchant = merchantResult.Data;
            merchant.Name = domainEvent.MerchantName;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> AddMerchantAddress(AddressAddedEvent domainEvent,
                                             CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            MerchantAddress merchantAddress = new MerchantAddress
            {
                MerchantId = domainEvent.MerchantId,
                AddressId = domainEvent.AddressId,
                AddressLine1 = domainEvent.AddressLine1,
                AddressLine2 = domainEvent.AddressLine2,
                AddressLine3 = domainEvent.AddressLine3,
                AddressLine4 = domainEvent.AddressLine4,
                Country = domainEvent.Country,
                PostalCode = domainEvent.PostalCode,
                Region = domainEvent.Region,
                Town = domainEvent.Town
            };

            await context.MerchantAddresses.AddAsync(merchantAddress, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddMerchantContact(ContactAddedEvent domainEvent,
                                             CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            MerchantContact merchantContact = new MerchantContact
            {
                MerchantId = domainEvent.MerchantId,
                Name = domainEvent.ContactName,
                ContactId = domainEvent.ContactId,
                EmailAddress = domainEvent.ContactEmailAddress,
                PhoneNumber = domainEvent.ContactPhoneNumber
            };

            await context.MerchantContacts.AddAsync(merchantContact, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddMerchantDevice(DeviceAddedToMerchantEvent domainEvent,
                                            CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            MerchantDevice merchantDevice = new() {
                MerchantId = domainEvent.MerchantId,
                DeviceId = domainEvent.DeviceId,
                DeviceIdentifier = domainEvent.DeviceIdentifier
            };

            await context.MerchantDevices.AddAsync(merchantDevice, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> SwapMerchantDevice(DeviceSwappedForMerchantEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Result<MerchantDevice> getOriginalDeviceResult = await context.LoadOriginalMerchantDevice(domainEvent, cancellationToken);
            if (getOriginalDeviceResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getOriginalDeviceResult);
            MerchantDevice? originalDevice = getOriginalDeviceResult.Data;

            originalDevice.IsEnabled = false;

            MerchantDevice newDevice = new() { DeviceId = domainEvent.DeviceId, IsEnabled = true, DeviceIdentifier = domainEvent.NewDeviceIdentifier, MerchantId = domainEvent.MerchantId };
            await context.MerchantDevices.AddAsync(newDevice, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddMerchantOperator(OperatorAssignedToMerchantEvent domainEvent,
                                              CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;
            String operatorName = domainEvent.Name;
            if (String.IsNullOrEmpty(operatorName))
            {
                // Lookup the operator
                Operator @operator = await context.Operators.SingleOrDefaultAsync(o => o.OperatorId == domainEvent.OperatorId, cancellationToken);
                operatorName = @operator.Name;
            }

            if (String.IsNullOrEmpty(operatorName))
            {
                return new Error(ErrorType.Failure, "Unable to get operator name and this can't be null");
            }

            MerchantOperator merchantOperator = new MerchantOperator
            {
                Name = operatorName,
                MerchantId = domainEvent.MerchantId,
                MerchantNumber = domainEvent.MerchantNumber,
                OperatorId = domainEvent.OperatorId,
                TerminalNumber = domainEvent.TerminalNumber
            };

            await context.MerchantOperators.AddAsync(merchantOperator, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddMerchantSecurityUser(SecurityUserAddedToMerchantEvent domainEvent,
                                                  CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            MerchantSecurityUser merchantSecurityUser = new MerchantSecurityUser
            {
                MerchantId = domainEvent.MerchantId,
                EmailAddress = domainEvent.EmailAddress,
                SecurityUserId = domainEvent.SecurityUserId
            };

            await context.MerchantSecurityUsers.AddAsync(merchantSecurityUser, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }
        public async Task<Result> UpdateMerchant(SettlementScheduleChangedEvent domainEvent,
                                                 CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Result<Merchant> merchantResult = await context.LoadMerchant(domainEvent, cancellationToken);
            if (merchantResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(merchantResult);
            var merchant = merchantResult.Data;

            merchant.SettlementSchedule = domainEvent.SettlementSchedule;
            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> RemoveOperatorFromMerchant(OperatorRemovedFromMerchantEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            MerchantOperator merchantOperator = await context.MerchantOperators.SingleOrDefaultAsync(o => o.OperatorId == domainEvent.OperatorId &&
                                                                                                          o.MerchantId == domainEvent.MerchantId,
                cancellationToken: cancellationToken);
            if (merchantOperator == null)
            {
                return new Error(ErrorType.NotFound, $"No operator {domainEvent.OperatorId} found for merchant {domainEvent.MerchantId}");
            }

            merchantOperator.IsDeleted = true;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> RemoveContractFromMerchant(ContractRemovedFromMerchantEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            MerchantContract merchantContract = await context.MerchantContracts.SingleOrDefaultAsync(o => o.ContractId == domainEvent.ContractId &&
                                                                                                          o.MerchantId == domainEvent.MerchantId,
                cancellationToken: cancellationToken);
            if (merchantContract == null)
            {
                return new Error(ErrorType.NotFound, $"No contract {domainEvent.ContractId} found for merchant {domainEvent.MerchantId}");
            }


            merchantContract.IsDeleted = true;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateMerchantAddress(MerchantAddressLine1UpdatedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getMerchantAddressResult = await context.LoadMerchantAddress(domainEvent, cancellationToken);
            if (getMerchantAddressResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getMerchantAddressResult);
            var merchantAddress = getMerchantAddressResult.Data;

            merchantAddress.AddressLine1 = domainEvent.AddressLine1;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateMerchantAddress(MerchantAddressLine2UpdatedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getMerchantAddressResult = await context.LoadMerchantAddress(domainEvent, cancellationToken);
            if (getMerchantAddressResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getMerchantAddressResult);
            var merchantAddress = getMerchantAddressResult.Data;

            merchantAddress.AddressLine2 = domainEvent.AddressLine2;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateMerchantAddress(MerchantAddressLine3UpdatedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getMerchantAddressResult = await context.LoadMerchantAddress(domainEvent, cancellationToken);
            if (getMerchantAddressResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getMerchantAddressResult);
            var merchantAddress = getMerchantAddressResult.Data;

            merchantAddress.AddressLine3 = domainEvent.AddressLine3;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateMerchantAddress(MerchantAddressLine4UpdatedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getMerchantAddressResult = await context.LoadMerchantAddress(domainEvent, cancellationToken);
            if (getMerchantAddressResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getMerchantAddressResult);
            var merchantAddress = getMerchantAddressResult.Data;

            merchantAddress.AddressLine4 = domainEvent.AddressLine4;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateMerchantAddress(MerchantCountyUpdatedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getMerchantAddressResult = await context.LoadMerchantAddress(domainEvent, cancellationToken);
            if (getMerchantAddressResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getMerchantAddressResult);
            var merchantAddress = getMerchantAddressResult.Data;

            merchantAddress.Country = domainEvent.Country;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateMerchantAddress(MerchantRegionUpdatedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getMerchantAddressResult = await context.LoadMerchantAddress(domainEvent, cancellationToken);
            if (getMerchantAddressResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getMerchantAddressResult);
            var merchantAddress = getMerchantAddressResult.Data;

            merchantAddress.Region = domainEvent.Region;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateMerchantAddress(MerchantTownUpdatedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getMerchantAddressResult = await context.LoadMerchantAddress(domainEvent, cancellationToken);
            if (getMerchantAddressResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getMerchantAddressResult);
            var merchantAddress = getMerchantAddressResult.Data;

            merchantAddress.Town = domainEvent.Town;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateMerchantAddress(MerchantPostalCodeUpdatedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getMerchantAddressResult = await context.LoadMerchantAddress(domainEvent, cancellationToken);
            if (getMerchantAddressResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getMerchantAddressResult);
            var merchantAddress = getMerchantAddressResult.Data;

            merchantAddress.PostalCode = domainEvent.PostalCode;

            return await context.SaveChangesAsync(cancellationToken);
        }
        
        public async Task<Result> UpdateMerchantContact(MerchantContactNameUpdatedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getMerchantContactResult = await context.LoadMerchantContact(domainEvent, cancellationToken);
            if (getMerchantContactResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getMerchantContactResult);
            var merchantContact = getMerchantContactResult.Data;

            merchantContact.Name = domainEvent.ContactName;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateMerchantContact(MerchantContactEmailAddressUpdatedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getMerchantContactResult = await context.LoadMerchantContact(domainEvent, cancellationToken);
            if (getMerchantContactResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getMerchantContactResult);
            var merchantContact = getMerchantContactResult.Data;

            merchantContact.EmailAddress = domainEvent.ContactEmailAddress;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateMerchantContact(MerchantContactPhoneNumberUpdatedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getMerchantContactResult = await context.LoadMerchantContact(domainEvent, cancellationToken);
            if (getMerchantContactResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getMerchantContactResult);
            var merchantContact = getMerchantContactResult.Data;

            merchantContact.PhoneNumber = domainEvent.ContactPhoneNumber;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateMerchantOpeningHours(MerchantOpeningHoursUpdatedEvent domainEvent,
                                                             CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;
            Result<MerchantOpeningHours> getMerchantOpeningHoursResult = await context.LoadMerchantOpeningHours(domainEvent, cancellationToken);
            Boolean merchantOpeningHoursNotFound = getMerchantOpeningHoursResult.GetErrors().Any(error => error.ErrorType == ErrorType.NotFound);
            if (getMerchantOpeningHoursResult.IsSuccess() == false && !merchantOpeningHoursNotFound)
                return ResultHelpers.CreateFailure(getMerchantOpeningHoursResult);

            if (merchantOpeningHoursNotFound) {
                // No opening hours so create a new row
                MerchantOpeningHours merchantOpeningHours = new MerchantOpeningHours { MerchantId = domainEvent.MerchantId };

                setOpeningHours[(DayOfWeek)domainEvent.DayOfWeek](merchantOpeningHours, domainEvent.Opening, domainEvent.Closing);

                await context.MerchantOpeningHours.AddAsync(merchantOpeningHours, cancellationToken);
            }
            else {
                // Update the existing row
                setOpeningHours[(DayOfWeek)domainEvent.DayOfWeek](getMerchantOpeningHoursResult.Data, domainEvent.Opening, domainEvent.Closing);
            }

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateMerchantSchedule(MerchantScheduleDomainEvents.MerchantScheduleMonthUpdatedEvent domainEvent,
                                                         CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Result<MerchantSchedule> merchantScheduleResult = await context.LoadMerchantSchedule(domainEvent, cancellationToken);
            if (merchantScheduleResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(merchantScheduleResult);

            Result<MerchantScheduleMonth> merchantScheduleMonthResult = await context.LoadMerchantScheduleMonth(domainEvent, cancellationToken);
            Boolean merchantScheduleMonthNotFound = merchantScheduleMonthResult.GetErrors().Any(error => error.ErrorType == ErrorType.NotFound);
            if (merchantScheduleMonthResult.IsSuccess() == false && !merchantScheduleMonthNotFound)
                return ResultHelpers.CreateFailure(merchantScheduleMonthResult);

            String closedDays = String.Join(",", domainEvent.ClosedDays.OrderBy(day => day));

            if (merchantScheduleMonthNotFound)
            {
                MerchantScheduleMonth merchantScheduleMonth = new()
                {
                    MerchantScheduleId = merchantScheduleResult.Data.MerchantScheduleId,
                    Month = domainEvent.Month,
                    ClosedDays = closedDays
                };

                await context.MerchantScheduleMonths.AddAsync(merchantScheduleMonth, cancellationToken);
            }
            else
            {
                merchantScheduleMonthResult.Data.ClosedDays = closedDays;
            }

            return await context.SaveChangesAsync(cancellationToken);
        }

        static readonly Dictionary<DayOfWeek, Action<MerchantOpeningHours, String, String>> setOpeningHours =
            new()
            {
                { DayOfWeek.Monday, (m,o,c) => { m.MondayOpening = o; m.MondayClosing = c; } },
                { DayOfWeek.Tuesday, (m,o,c) => { m.TuesdayOpening = o; m.TuesdayClosing = c; } },
                { DayOfWeek.Wednesday, (m,o,c) => { m.WednesdayOpening = o; m.WednesdayClosing = c; } },
                { DayOfWeek.Thursday, (m,o,c) => { m.ThursdayOpening = o; m.ThursdayClosing = c; } },
                { DayOfWeek.Friday, (m,o,c) => { m.FridayOpening = o; m.FridayClosing = c; } },
                { DayOfWeek.Saturday, (m,o,c) => { m.SaturdayOpening = o; m.SaturdayClosing = c; } },
                { DayOfWeek.Sunday, (m,o,c) => { m.SundayOpening = o; m.SundayClosing = c; } }
            };

        public async Task<Result> AddContractToMerchant(ContractAddedToMerchantEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            MerchantContract merchantContract = new MerchantContract
            {
                MerchantId = domainEvent.MerchantId,
                ContractId = domainEvent.ContractId
            };

            await context.MerchantContracts.AddAsync(merchantContract, cancellationToken);
            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> UpdateFileLine(DuplicateFileLineAddedEvent domainEvent, CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            return await this.UpdateFileLineStatus(context,
                domainEvent.FileId,
                domainEvent.LineNumber,
                Guid.Empty,
                "D",
                cancellationToken);
        }

        public async Task<Result> UpdateMerchant(MerchantReferenceAllocatedEvent domainEvent,
                                                 CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Result<Merchant> merchantResult = await context.LoadMerchant(domainEvent, cancellationToken);
            if (merchantResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(merchantResult);
            var merchant = merchantResult.Data;

            merchant.Reference = domainEvent.MerchantReference;
            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result<List<MerchantModel>>> GetMerchants(Guid estateId,
                                                                   CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, estateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            List<Merchant> merchants = await (from m in context.Merchants where m.EstateId == estateId select m).ToListAsync(cancellationToken);
            List<MerchantAddress> merchantAddresses = await (from a in context.MerchantAddresses where merchants.Select(m => m.MerchantId).Contains(a.MerchantId) select a).ToListAsync(cancellationToken);
            List<MerchantContact> merchantContacts = await (from c in context.MerchantContacts where merchants.Select(m => m.MerchantId).Contains(c.MerchantId) select c).ToListAsync(cancellationToken);
            List<MerchantOperator> merchantOperators = await (from o in context.MerchantOperators where merchants.Select(m => m.MerchantId).Contains(o.MerchantId) select o).ToListAsync(cancellationToken);
            List<MerchantSecurityUser> merchantSecurityUsers = await (from u in context.MerchantSecurityUsers where merchants.Select(m => m.MerchantId).Contains(u.MerchantId) select u).ToListAsync(cancellationToken);
            List<MerchantDevice> merchantDevices = await (from d in context.MerchantDevices where merchants.Select(m => m.MerchantId).Contains(d.MerchantId) select d).ToListAsync(cancellationToken);
            List<MerchantSchedule> merchantSchedules = await (from s in context.MerchantSchedules where merchants.Select(m => m.MerchantId).Contains(s.MerchantId) select s).ToListAsync(cancellationToken);
            List<MerchantScheduleMonth> merchantScheduleMonths = await (from sm in context.MerchantScheduleMonths
                                                                        where merchantSchedules.Select(s => s.MerchantScheduleId).Contains(sm.MerchantScheduleId)
                                                                        select sm).ToListAsync(cancellationToken);

            if (merchants.Any() == false)
            {
                return new Error(ErrorType.NotFound, $"No merchants found for estate {estateId}");
            }

            List<MerchantModel> models = new List<MerchantModel>();

            foreach (Merchant m in merchants)
            {
                List<MerchantAddress> a = merchantAddresses.Where(ma => ma.MerchantId == m.MerchantId).ToList();
                List<MerchantContact> c = merchantContacts.Where(mc => mc.MerchantId == m.MerchantId).ToList();
                List<MerchantOperator> o = merchantOperators.Where(mo => mo.MerchantId == m.MerchantId).ToList();
                List<MerchantSecurityUser> u = merchantSecurityUsers.Where(msu => msu.MerchantId == m.MerchantId).ToList();
                List<MerchantDevice> d = merchantDevices.Where(ma => ma.MerchantId == m.MerchantId).ToList();
                List<MerchantSchedule> s = merchantSchedules.Where(ms => ms.MerchantId == m.MerchantId).ToList();

                models.Add(ModelFactory.ConvertFrom(estateId, m, a, c, o, d, u, (Schedules: s, Months: merchantScheduleMonths)));
            }

            return Results.Ok(models);
        }

        public async Task<Result<MerchantModel>> GetMerchant(Guid estateId,
                                                             Guid merchantId,
                                                             CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, estateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Merchant? merchant = await (from m in context.Merchants where m.EstateId == estateId && m.MerchantId == merchantId select m).SingleOrDefaultAsync(cancellationToken);
            List<MerchantAddress> merchantAddresses = await (from a in context.MerchantAddresses where a.MerchantId == merchantId select a).ToListAsync(cancellationToken);
            List<MerchantContact> merchantContacts = await (from c in context.MerchantContacts where c.MerchantId == merchantId select c).ToListAsync(cancellationToken);
            List<MerchantOperator> merchantOperators = await (from o in context.MerchantOperators where o.MerchantId == merchantId select o).ToListAsync(cancellationToken);
            List<MerchantSecurityUser> merchantSecurityUsers = await (from u in context.MerchantSecurityUsers where u.MerchantId == merchantId select u).ToListAsync(cancellationToken);
            List<MerchantDevice> merchantDevices = await (from d in context.MerchantDevices where d.MerchantId == merchantId select d).ToListAsync(cancellationToken);
            List<MerchantSchedule> merchantSchedules = await (from s in context.MerchantSchedules where s.MerchantId == merchantId select s).ToListAsync(cancellationToken);
            List<MerchantScheduleMonth> merchantScheduleMonths = await (from sm in context.MerchantScheduleMonths
                                                                        where merchantSchedules.Select(s => s.MerchantScheduleId).Contains(sm.MerchantScheduleId)
                                                                        select sm).ToListAsync(cancellationToken);

            if (merchant == null) {
                return new Error(ErrorType.NotFound, $"No merchant found for estate {estateId} and merchant {merchantId}");
            }

            MerchantModel model = ModelFactory.ConvertFrom(estateId, merchant, merchantAddresses, merchantContacts, merchantOperators, merchantDevices, merchantSecurityUsers, (Schedules: merchantSchedules, Months: merchantScheduleMonths));

            return Results.Ok(model);
        }

        public async Task<Result<MerchantScheduleModel>> GetMerchantSchedule(Guid estateId,
                                                                             Guid merchantId,
                                                                             Int32 year,
                                                                             CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, estateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            MerchantSchedule merchantSchedule = await (from s in context.MerchantSchedules
                                                       where s.EstateId == estateId &&
                                                             s.MerchantId == merchantId &&
                                                             s.Year == year
                                                       select s).SingleOrDefaultAsync(cancellationToken);

            if (merchantSchedule == null)
            {
                return new Error(ErrorType.NotFound, $"No merchant schedule found for Merchant [{merchantId}] in Year [{year}]");
            }

            List<MerchantScheduleMonth> merchantScheduleMonths = await (from sm in context.MerchantScheduleMonths
                                                                        where sm.MerchantScheduleId == merchantSchedule.MerchantScheduleId
                                                                        orderby sm.Month
                                                                        select sm).ToListAsync(cancellationToken);

            MerchantScheduleModel schedule = new()
            {
                MerchantScheduleId = merchantSchedule.MerchantScheduleId,
                EstateId = merchantSchedule.EstateId,
                MerchantId = merchantSchedule.MerchantId,
                Year = merchantSchedule.Year,
                Months = merchantScheduleMonths.Select(month => new TransactionProcessor.Models.MerchantSchedule.MerchantScheduleMonth
                {
                    Month = month.Month,
                    ClosedDays = month.ClosedDays
                                      .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                      .Select(day => Int32.TryParse(day, out Int32 parsedDay) ? (Int32?)parsedDay : null)
                                      .Where(day => day.HasValue)
                                      .Select(day => day.Value)
                                      .ToList()
                }).ToList()
            };

            return Results.Ok(schedule);
        }

        public async Task<Result<List<ContractModel>>> GetMerchantContracts(Guid estateId,
                                                                            Guid merchantId,
                                                                            CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, estateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var query = await (from c in context.Contracts
                               join cp in context.ContractProducts on c.ContractId equals cp.ContractId
                               join eo in context.Operators on c.OperatorId equals eo.OperatorId
                               join m in context.Merchants on c.EstateId equals m.EstateId
                               join e in context.Estates on c.EstateId equals e.EstateId
                               join mc in context.MerchantContracts on new { c.ContractId, m.MerchantId } equals new { mc.ContractId, mc.MerchantId }
                               where m.MerchantId == merchantId && e.EstateId == estateId
                               select new
                               {
                                   Contract = c,
                                   Product = cp,
                                   Operator = eo
                               }).ToListAsync(cancellationToken);

            List<ContractModel> contracts = new List<ContractModel>();

            foreach (var contractData in query)
            {
                ContractModel contract = this.GetOrCreateMerchantContract(contracts, estateId, contractData.Contract, contractData.Operator);
                this.AddProductIfRequired(contract, contractData.Product);
            }

            return Results.Ok(contracts);
        }

        public async Task<Result<List<ContractModel>>> GetContracts(Guid estateId,
                                                            CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, estateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var query = await (from c in context.Contracts
                               join cp in context.ContractProducts on c.ContractId equals cp.ContractId into cps
                               from contractprouduct in cps.DefaultIfEmpty()
                               join eo in context.Operators on c.OperatorId equals eo.OperatorId
                               join e in context.Estates on eo.EstateId equals e.EstateId
                               select new
                               {
                                   Estate = e,
                                   Contract = c,
                                   Product = contractprouduct,
                                   Operator = eo
                               }).ToListAsync(cancellationToken);

            List<ContractModel> contracts = new List<ContractModel>();

            foreach (var contractData in query)
            {
                ContractModel contract = this.GetOrCreateContract(contracts, contractData.Estate, contractData.Contract, contractData.Operator);
                this.AddProductIfRequired(contract, contractData.Product);
            }

            return Results.Ok(contracts);
        }

        public async Task<Result<Models.Estate.Estate>> GetEstate(Guid estateId,
                                                           CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, estateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Database.Entities.Estate? estate = await context.Estates.SingleOrDefaultAsync(e => e.EstateId == estateId, cancellationToken);

            if (estate == null)
            {
                return new Error(ErrorType.NotFound, $"No estate found in read model with Id [{estateId}]");
            }

            List<EstateSecurityUser> estateSecurityUsers = await context.EstateSecurityUsers.Where(esu => esu.EstateId == estate.EstateId).ToListAsync(cancellationToken);
            List<Database.Entities.Operator> operators = await context.Operators.Where(eo => eo.EstateId == estate.EstateId).ToListAsync(cancellationToken);

            return Results.Ok(ModelFactory.ConvertFrom(estate, estateSecurityUsers, operators));
        }

        private ContractModel GetOrCreateMerchantContract(List<ContractModel> contracts,
                                                          Guid estateId,
                                                          Contract contractData,
                                                          Operator operatorData)
        {
            ContractModel contract = contracts.SingleOrDefault(c => c.ContractId == contractData.ContractId);

            if (contract != null)
            {
                return contract;
            }

            contract = new ContractModel
            {
                OperatorId = contractData.OperatorId,
                OperatorName = operatorData.Name,
                Products = new List<Product>(),
                Description = contractData.Description,
                IsCreated = true,
                ContractId = contractData.ContractId,
                ContractReportingId = contractData.ContractReportingId,
                EstateId = estateId
            };

            contracts.Add(contract);

            return contract;
        }

        private ContractModel GetOrCreateContract(List<ContractModel> contracts,
                                                  Estate estate,
                                                  Contract contractData,
                                                  Operator operatorData)
        {
            ContractModel contract = contracts.SingleOrDefault(c => c.ContractId == contractData.ContractId);

            if (contract != null)
            {
                return contract;
            }

            contract = new ContractModel
            {
                EstateReportingId = estate.EstateReportingId,
                EstateId = estate.EstateId,
                OperatorId = contractData.OperatorId,
                OperatorName = operatorData.Name,
                Products = new List<Product>(),
                Description = contractData.Description,
                IsCreated = true,
                ContractId = contractData.ContractId,
                ContractReportingId = contractData.ContractReportingId
            };

            contracts.Add(contract);

            return contract;
        }

        private void AddProductIfRequired(ContractModel contract,
                                          ContractProduct product)
        {
            if (product == null)
            {
                return;
            }

            Boolean productFound = contract.Products.Any(p => p.ContractProductId == product.ContractProductId);

            if (!productFound)
            {
                contract.Products.Add(new Product
                {
                    ContractProductId = product.ContractProductId,
                    TransactionFees = null,
                    Value = product.Value,
                    Name = product.ProductName,
                    DisplayText = product.DisplayText,
                    ContractProductReportingId = product.ContractProductReportingId
                });
            }
        }

        public async Task<Result> AddContractProductTransactionFee(ContractDomainEvents.TransactionFeeForProductAddedToContractEvent domainEvent,
                                                                   CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            ContractProductTransactionFee contractProductTransactionFee = new ContractProductTransactionFee
            {
                ContractProductId = domainEvent.ProductId,
                Description = domainEvent.Description,
                Value = domainEvent.Value,
                ContractProductTransactionFeeId = domainEvent.TransactionFeeId,
                CalculationType = domainEvent.CalculationType,
                IsEnabled = true,
                FeeType = domainEvent.FeeType
            };

            await context.ContractProductTransactionFees.AddAsync(contractProductTransactionFee, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddEstate(EstateDomainEvents.EstateCreatedEvent domainEvent,
                                            CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            // Add the estate to the read model
            Database.Entities.Estate estate = new Database.Entities.Estate
            {
                EstateId = domainEvent.EstateId,
                Name = domainEvent.EstateName,
                Reference = String.Empty
            };
            await context.Estates.AddAsync(estate, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddEstateSecurityUser(EstateDomainEvents.SecurityUserAddedToEstateEvent domainEvent,
                                                        CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            EstateSecurityUser estateSecurityUser = new EstateSecurityUser
            {
                EstateId = domainEvent.EstateId,
                EmailAddress = domainEvent.EmailAddress,
                SecurityUserId = domainEvent.SecurityUserId,
                CreatedDateTime = domainEvent.EventTimestamp.DateTime
            };

            await context.EstateSecurityUsers.AddAsync(estateSecurityUser, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddProductDetailsToTransaction(TransactionDomainEvents.ProductDetailsAddedToTransactionEvent domainEvent,
                                                                 CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getTransactionResult = await context.LoadTransaction(domainEvent, cancellationToken);
            if (getTransactionResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getTransactionResult);
            var getContractResult = await context.LoadContract(domainEvent, cancellationToken);
            if (getContractResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getContractResult);

            
            var transaction = getTransactionResult.Data;
            var contract = getContractResult.Data;

            transaction.ContractId = domainEvent.ContractId;
            transaction.ContractProductId = domainEvent.ProductId;
            transaction.OperatorId = contract.OperatorId;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> AddSettledMerchantFeeToSettlement(TransactionDomainEvents.SettledMerchantFeeAddedToTransactionEvent domainEvent,
                                                                    CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            MerchantSettlementFee merchantSettlementFee = new MerchantSettlementFee
            {
                SettlementId = domainEvent.SettlementId,
                CalculatedValue = domainEvent.CalculatedValue,
                FeeCalculatedDateTime = domainEvent.FeeCalculatedDateTime,
                ContractProductTransactionFeeId = domainEvent.FeeId,
                FeeValue = domainEvent.FeeValue,
                IsSettled = true,
                MerchantId = domainEvent.MerchantId,
                TransactionId = domainEvent.TransactionId
            };
            await context.MerchantSettlementFees.AddAsync(merchantSettlementFee, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddSourceDetailsToTransaction(TransactionDomainEvents.TransactionSourceAddedToTransactionEvent domainEvent,
                                                                CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getTransactionResult = await context.LoadTransaction(domainEvent, cancellationToken);
            if (getTransactionResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getTransactionResult);
            var transaction = getTransactionResult.Data;

            transaction.TransactionSource = domainEvent.TransactionSource;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> CompleteReconciliation(ReconciliationDomainEvents.ReconciliationHasCompletedEvent domainEvent,
                                                         CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getReconcilationResult = await context.LoadReconcilation(domainEvent, cancellationToken);
            if (getReconcilationResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getReconcilationResult);
            var reconciliation = getReconcilationResult.Data;

            reconciliation.IsCompleted = true;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> CompleteTransaction(TransactionDomainEvents.TransactionHasBeenCompletedEvent domainEvent,
                                                      CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getTransactionResult = await context.LoadTransaction(domainEvent, cancellationToken);
            if (getTransactionResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getTransactionResult);
            var transaction = getTransactionResult.Data;

            transaction.IsCompleted = true;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> CreateFloat(FloatDomainEvents.FloatCreatedEvent domainEvent,
                                              CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Database.Entities.Float floatRecord = new Database.Entities.Float
            {
                CreatedDate = DateOnly.FromDateTime(domainEvent.CreatedDateTime.Date),
                CreatedDateTime = domainEvent.CreatedDateTime,
                EstateId = domainEvent.EstateId,
                FloatId = domainEvent.FloatId,
            };
            await context.Floats.AddAsync(floatRecord, cancellationToken);
            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> CreateFloat(FloatDomainEvents.FloatCreatedForContractProductEvent domainEvent,
                                              CancellationToken cancellationToken)
        {
            return await this.CreateFloat(new FloatDomainEvents.FloatCreatedEvent(domainEvent.FloatId, domainEvent.EstateId, domainEvent.CreatedDateTime), cancellationToken);
        }

        public async Task<Result> CreateFloatActivity(FloatDomainEvents.FloatCreditPurchasedEvent domainEvent,
                                                      CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            FloatActivity floatActivity = new FloatActivity
            {
                ActivityDate = DateOnly.FromDateTime(domainEvent.CreditPurchasedDateTime.Date),
                ActivityDateTime = domainEvent.CreditPurchasedDateTime,
                Amount = domainEvent.Amount,
                CostPrice = domainEvent.CostPrice,
                CreditOrDebit = "C",
                EventId = domainEvent.EventId,
                FloatId = domainEvent.FloatId
            };
            await context.FloatActivity.AddAsync(floatActivity, cancellationToken);
            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> CreateFloatActivity(FloatDomainEvents.FloatDecreasedByTransactionEvent domainEvent,
                                                      CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getTransactionResult = await context.LoadTransaction(domainEvent, cancellationToken);
            if (getTransactionResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getTransactionResult);
            var transaction = getTransactionResult.Data;

            FloatActivity floatActivity = new FloatActivity
            {
                ActivityDate = transaction.TransactionDate,
                ActivityDateTime = transaction.TransactionDateTime,
                Amount = domainEvent.Amount,
                CostPrice = 0,
                CreditOrDebit = "D",
                EventId = domainEvent.EventId,
                FloatId = domainEvent.FloatId
            };
            await context.FloatActivity.AddAsync(floatActivity, cancellationToken);
            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> CreateReadModel(EstateDomainEvents.EstateCreatedEvent domainEvent,
                                                  CancellationToken cancellationToken) {
            try {
                using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
                await using EstateManagementContext context = resolvedContext.Context;

                Logger.LogInformation("Starting read model migration for estate [{EstateId}], event [{EventId}]", domainEvent.EstateId, domainEvent.EventId);
                await context.MigrateAsync(cancellationToken);
                Logger.LogWarning("Read model migration completed for estate [{EstateId}], event [{EventId}]", domainEvent.EstateId, domainEvent.EventId);
                return Results.Ok();
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested) {
                Logger.LogError("Read model initialization or migration failed for estate [{EstateId}], event [{EventId}]. Details [{Details}]",
                    domainEvent.EstateId, domainEvent.EventId, ExceptionDiagnostics.Describe(ex));
                throw;
            }
        }

        public async Task<Result> CreateSettlement(SettlementDomainEvents.SettlementCreatedForDateEvent domainEvent,
                                                   CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Database.Entities.Settlement settlement = new Database.Entities.Settlement
            {
                EstateId = domainEvent.EstateId,
                MerchantId = domainEvent.MerchantId,
                IsCompleted = false,
                SettlementDate = DateOnly.FromDateTime(domainEvent.SettlementDate.Date),
                SettlementId = domainEvent.SettlementId
            };

            await context.Settlements.AddAsync(settlement, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> DisableContractProductTransactionFee(ContractDomainEvents.TransactionFeeForProductDisabledEvent domainEvent,
                                                                       CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Result<ContractProductTransactionFee> loadContractProductTransactionFeeResult = await context.LoadContractProductTransactionFee(domainEvent, cancellationToken);
            if (loadContractProductTransactionFeeResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(loadContractProductTransactionFeeResult);

            ContractProductTransactionFee transactionFee = loadContractProductTransactionFeeResult.Data;

            transactionFee.IsEnabled = false;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> MarkMerchantFeeAsSettled(SettlementDomainEvents.MerchantFeeSettledEvent domainEvent,
                                                           CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            MerchantSettlementFee merchantFee = await context.MerchantSettlementFees.Where(m =>
                    m.MerchantId == domainEvent.MerchantId &&
                    m.TransactionId == domainEvent.TransactionId &&
                    m.SettlementId == domainEvent.SettlementId &&
                    m.ContractProductTransactionFeeId == domainEvent.FeeId)
                .SingleOrDefaultAsync(cancellationToken);

            if (merchantFee == null)
            {
                return new Error(ErrorType.NotFound, "Merchant Fee not found to update as settled");
            }

            merchantFee.IsSettled = true;
            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> MarkSettlementAsCompleted(SettlementDomainEvents.SettlementCompletedEvent domainEvent,
                                                            CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getSettlementResult = await context.LoadSettlement(domainEvent, cancellationToken);
            if (getSettlementResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getSettlementResult);
            var settlement = getSettlementResult.Data;

            settlement.IsCompleted = true;
            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> MarkSettlementAsProcessingStarted(SettlementDomainEvents.SettlementProcessingStartedEvent domainEvent,
                                                                    CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getSettlementResult = await context.LoadSettlement(domainEvent, cancellationToken);
            if (getSettlementResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getSettlementResult);
            var settlement = getSettlementResult.Data;
            settlement.ProcessingStarted = true;
            settlement.ProcessingStartedDateTIme = domainEvent.ProcessingStartedDateTime;

            return await context.SaveChangesAsync(cancellationToken);
        }

        private readonly List<String> AdditionalRequestFields = new List<String>{
            "Amount",
            "CustomerAccountNumber"
        };


        private readonly List<String> AdditionalResponseFields = new List<String>();

        public async Task<Result> RecordTransactionAdditionalRequestData(TransactionDomainEvents.AdditionalRequestDataRecordedEvent domainEvent,
                                                                         CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            TransactionAdditionalRequestData additionalRequestData = new TransactionAdditionalRequestData
            {
                TransactionId = domainEvent.TransactionId,
                Metadata = StringSerialiser.Serialise(domainEvent.AdditionalTransactionRequestMetadata)
            };

            foreach (String additionalRequestField in this.AdditionalRequestFields)
            {
                Logger.LogDebug($"Field to look for [{additionalRequestField}]");
            }

            foreach (KeyValuePair<String, String> additionalRequestField in domainEvent.AdditionalTransactionRequestMetadata)
            {
                Logger.LogDebug($"Key: [{additionalRequestField.Key}] Value: [{additionalRequestField.Value}]");
            }

            foreach (String additionalRequestField in this.AdditionalRequestFields)
            {
                if (domainEvent.AdditionalTransactionRequestMetadata.Any(m => m.Key.ToLower() == additionalRequestField.ToLower()))
                {
                    Type dbTableType = additionalRequestData.GetType();
                    PropertyInfo propertyInfo = dbTableType.GetProperty(additionalRequestField);

                    if (propertyInfo != null)
                    {
                        String value = domainEvent.AdditionalTransactionRequestMetadata.Single(m => m.Key.ToLower() == additionalRequestField.ToLower()).Value;
                        propertyInfo.SetValue(additionalRequestData, value);
                    }
                    else
                    {
                        Logger.LogInformation("propertyInfo == null");
                    }
                }
            }

            await context.TransactionsAdditionalRequestData.AddAsync(additionalRequestData, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> RecordTransactionAdditionalResponseData(TransactionDomainEvents.AdditionalResponseDataRecordedEvent domainEvent,
                                                                          CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            TransactionAdditionalResponseData additionalResponseData = new TransactionAdditionalResponseData
            {
                TransactionId = domainEvent.TransactionId,
                Metadata = StringSerialiser.Serialise(domainEvent.AdditionalTransactionResponseMetadata)
            };

            foreach (String additionalResponseField in this.AdditionalResponseFields)
            {
                if (domainEvent.AdditionalTransactionResponseMetadata.Any(m => m.Key.ToLower() == additionalResponseField.ToLower()))
                {
                    Type dbTableType = additionalResponseData.GetType();
                    PropertyInfo propertyInfo = dbTableType.GetProperty(additionalResponseField);

                    if (propertyInfo != null)
                    {
                        propertyInfo.SetValue(additionalResponseData,
                            domainEvent.AdditionalTransactionResponseMetadata.Single(m => m.Key.ToLower() == additionalResponseField.ToLower()).Value);
                    }
                }
            }

            await context.TransactionsAdditionalResponseData.AddAsync(additionalResponseData, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> SetTransactionAmount(TransactionDomainEvents.AdditionalRequestDataRecordedEvent domainEvent,
                                                       CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getTransactionResult = await context.LoadTransaction(domainEvent, cancellationToken);
            if (getTransactionResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getTransactionResult);
            var transaction = getTransactionResult.Data;

            foreach (String additionalRequestField in this.AdditionalRequestFields)
            {
                if (domainEvent.AdditionalTransactionRequestMetadata.Any(m => m.Key.ToLower() == additionalRequestField.ToLower()))
                {
                    if (additionalRequestField == "Amount")
                    {
                        String value = domainEvent.AdditionalTransactionRequestMetadata.Single(m => m.Key.ToLower() == additionalRequestField.ToLower()).Value;
                        // Load this value to the transaction as well
                        transaction.TransactionAmount = Decimal.Parse(value);
                        break;
                    }
                }
            }

            context.Transactions.Entry(transaction).State = EntityState.Modified;
            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> StartReconciliation(ReconciliationDomainEvents.ReconciliationHasStartedEvent domainEvent,
                                                      CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Database.Entities.Reconciliation reconciliation = new Database.Entities.Reconciliation
            {
                MerchantId = domainEvent.MerchantId,
                TransactionDate = DateOnly.FromDateTime(domainEvent.TransactionDateTime.Date),
                TransactionDateTime = domainEvent.TransactionDateTime,
                TransactionTime = domainEvent.TransactionDateTime.TimeOfDay,
                TransactionId = domainEvent.TransactionId,
            };

            await context.Reconciliations.AddAsync(reconciliation, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> StartTransaction(TransactionDomainEvents.TransactionHasStartedEvent domainEvent,
                                                   CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Database.Entities.Transaction t = new Database.Entities.Transaction
            {
                MerchantId = domainEvent.MerchantId,
                TransactionDate = DateOnly.FromDateTime(domainEvent.TransactionDateTime.Date),
                TransactionDateTime = domainEvent.TransactionDateTime,
                TransactionTime = domainEvent.TransactionDateTime.TimeOfDay,
                TransactionId = domainEvent.TransactionId,
                TransactionNumber = domainEvent.TransactionNumber,
                TransactionReference = domainEvent.TransactionReference,
                TransactionType = domainEvent.TransactionType,
                DeviceIdentifier = domainEvent.DeviceIdentifier
            };

            if (domainEvent.TransactionAmount.HasValue)
            {
                t.TransactionAmount = domainEvent.TransactionAmount.Value;
            }

            await context.AddAsync(t, cancellationToken);

            Logger.LogDebug($"Transaction Loaded with Id [{domainEvent.TransactionId}]");
            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> UpdateEstate(EstateDomainEvents.EstateReferenceAllocatedEvent domainEvent,
                                               CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getEstateResult = await context.LoadEstate(domainEvent, cancellationToken);
            if (getEstateResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getEstateResult);

            var estate = getEstateResult.Data;
            estate.Reference = domainEvent.EstateReference;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateMerchant(TransactionDomainEvents.TransactionHasBeenCompletedEvent domainEvent,
                                                 CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Result<Merchant> merchantResult = await context.LoadMerchant(domainEvent, cancellationToken);
            if (merchantResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(merchantResult);
            var merchant = merchantResult.Data;

            if (domainEvent.CompletedDateTime > merchant.LastSaleDateTime)
            {
                merchant.LastSaleDate = DateOnly.FromDateTime(domainEvent.CompletedDateTime.Date);
                merchant.LastSaleDateTime = domainEvent.CompletedDateTime;
            }

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateReconciliationOverallTotals(ReconciliationDomainEvents.OverallTotalsRecordedEvent domainEvent,
                                                                    CancellationToken cancellationToken) {

            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getReconcilationResult = await context.LoadReconcilation(domainEvent, cancellationToken);
            if (getReconcilationResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getReconcilationResult);
            var reconciliation = getReconcilationResult.Data;

            reconciliation.TransactionCount = domainEvent.TransactionCount;
            reconciliation.TransactionValue = domainEvent.TransactionValue;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateReconciliationStatus(ReconciliationDomainEvents.ReconciliationHasBeenLocallyAuthorisedEvent domainEvent,
                                                             CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getReconcilationResult = await context.LoadReconcilation(domainEvent, cancellationToken);
            if (getReconcilationResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getReconcilationResult);
            var reconciliation = getReconcilationResult.Data;

            reconciliation.IsAuthorised = true;
            reconciliation.ResponseCode = domainEvent.ResponseCode;
            reconciliation.ResponseMessage = domainEvent.ResponseMessage;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateReconciliationStatus(ReconciliationDomainEvents.ReconciliationHasBeenLocallyDeclinedEvent domainEvent,
                                                             CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getReconcilationResult = await context.LoadReconcilation(domainEvent, cancellationToken);
            if (getReconcilationResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getReconcilationResult);
            var reconciliation = getReconcilationResult.Data;

            reconciliation.IsAuthorised = false;
            reconciliation.ResponseCode = domainEvent.ResponseCode;
            reconciliation.ResponseMessage = domainEvent.ResponseMessage;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateTransactionAuthorisation(TransactionDomainEvents.TransactionHasBeenLocallyAuthorisedEvent domainEvent,
                                                                 CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getTransactionResult = await context.LoadTransaction(domainEvent, cancellationToken);
            if (getTransactionResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getTransactionResult);
            var transaction = getTransactionResult.Data;

            transaction.IsAuthorised = true;
            transaction.ResponseCode = domainEvent.ResponseCode;
            transaction.AuthorisationCode = domainEvent.AuthorisationCode;
            transaction.ResponseMessage = domainEvent.ResponseMessage;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateTransactionAuthorisation(TransactionDomainEvents.TransactionHasBeenLocallyDeclinedEvent domainEvent,
                                                                 CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getTransactionResult = await context.LoadTransaction(domainEvent, cancellationToken);
            if (getTransactionResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getTransactionResult);
            var transaction = getTransactionResult.Data;

            transaction.IsAuthorised = false;
            transaction.ResponseCode = domainEvent.ResponseCode;
            transaction.ResponseMessage = domainEvent.ResponseMessage;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateTransactionAuthorisation(TransactionDomainEvents.TransactionAuthorisedByOperatorEvent domainEvent,
                                                                 CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getTransactionResult = await context.LoadTransaction(domainEvent, cancellationToken);
            if (getTransactionResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getTransactionResult);
            var transaction = getTransactionResult.Data;

            transaction.IsAuthorised = true;
            transaction.ResponseCode = domainEvent.ResponseCode;
            transaction.AuthorisationCode = domainEvent.AuthorisationCode;
            transaction.ResponseMessage = domainEvent.ResponseMessage;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateTransactionAuthorisation(TransactionDomainEvents.TransactionDeclinedByOperatorEvent domainEvent,
                                                                 CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getTransactionResult = await context.LoadTransaction(domainEvent, cancellationToken);
            if (getTransactionResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getTransactionResult);
            var transaction = getTransactionResult.Data;

            transaction.IsAuthorised = false;
            transaction.ResponseCode = domainEvent.ResponseCode;
            transaction.ResponseMessage = domainEvent.ResponseMessage;

            return await context.SaveChangesAsync(cancellationToken);
        }
        
        public async Task<Result<List<Models.Operator.Operator>>> GetOperators(Guid estateId, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, estateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Database.Entities.Estate estate = await context.Estates.SingleOrDefaultAsync(e => e.EstateId == estateId, cancellationToken: cancellationToken);
            List<Database.Entities.Operator> operators = await (from o in context.Operators where o.EstateId == estate.EstateId select o).ToListAsync(cancellationToken);

            List<Models.Operator.Operator> models = new();

            foreach (Database.Entities.Operator @operator in operators)
            {
                models.Add(new Models.Operator.Operator
                {
                    OperatorId = @operator.OperatorId,
                    RequireCustomTerminalNumber = @operator.RequireCustomTerminalNumber,
                    RequireCustomMerchantNumber = @operator.RequireCustomMerchantNumber,
                    Name = @operator.Name,
                });
            }

            return Results.Ok(models);
        }

        public async Task<Result> UpdateOperator(OperatorDomainEvents.OperatorNameUpdatedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Result<Database.Entities.Operator> operatorResult = await context.LoadOperator(domainEvent, cancellationToken);
            if (operatorResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(operatorResult);
            Database.Entities.Operator @operator = operatorResult.Data;
            @operator.Name = domainEvent.Name;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateOperator(OperatorDomainEvents.OperatorRequireCustomMerchantNumberChangedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Result<Database.Entities.Operator> operatorResult = await context.LoadOperator(domainEvent, cancellationToken);
            if (operatorResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(operatorResult);
            Database.Entities.Operator @operator = operatorResult.Data;

            @operator.RequireCustomMerchantNumber = domainEvent.RequireCustomMerchantNumber;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateOperator(OperatorDomainEvents.OperatorRequireCustomTerminalNumberChangedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Result<Database.Entities.Operator> operatorResult = await context.LoadOperator(domainEvent, cancellationToken);
            if (operatorResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(operatorResult);
            Database.Entities.Operator @operator = operatorResult.Data;

            @operator.RequireCustomTerminalNumber = domainEvent.RequireCustomTerminalNumber;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> AddOperator(OperatorDomainEvents.OperatorCreatedEvent domainEvent, CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Database.Entities.Operator @operator = new Database.Entities.Operator
            {
                RequireCustomTerminalNumber = domainEvent.RequireCustomTerminalNumber,
                OperatorId = domainEvent.OperatorId,
                Name = domainEvent.Name,
                RequireCustomMerchantNumber = domainEvent.RequireCustomMerchantNumber,
                EstateId = domainEvent.EstateId
            };

            await context.Operators.AddAsync(@operator, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddContract(ContractDomainEvents.ContractCreatedEvent domainEvent,
                                              CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            Contract contract = new Contract
            {
                EstateId = domainEvent.EstateId,
                OperatorId = domainEvent.OperatorId,
                ContractId = domainEvent.ContractId,
                Description = domainEvent.Description
            };

            await context.Contracts.AddAsync(contract, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddContractProduct(ContractDomainEvents.VariableValueProductAddedToContractEvent domainEvent,
                                                     CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            ContractProduct contractProduct = new ContractProduct
            {
                ContractId = domainEvent.ContractId,
                ContractProductId = domainEvent.ProductId,
                DisplayText = domainEvent.DisplayText,
                ProductName = domainEvent.ProductName,
                Value = null,
                ProductType = domainEvent.ProductType
            };

            await context.ContractProducts.AddAsync(contractProduct, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddContractProduct(ContractDomainEvents.FixedValueProductAddedToContractEvent domainEvent,
                                                     CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            ContractProduct contractProduct = new ContractProduct
            {
                ContractId = domainEvent.ContractId,
                ContractProductId = domainEvent.ProductId,
                DisplayText = domainEvent.DisplayText,
                ProductName = domainEvent.ProductName,
                Value = domainEvent.Value,
                ProductType = domainEvent.ProductType
            };

            await context.ContractProducts.AddAsync(contractProduct, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> MarkStatementAsGenerated(StatementGeneratedEvent domainEvent,
                                                           CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getLoadStatementHeaderResult = await context.LoadStatementHeader(domainEvent, cancellationToken);
            if (getLoadStatementHeaderResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getLoadStatementHeaderResult);
            var statementHeader = getLoadStatementHeaderResult.Data;

            statementHeader.StatementGeneratedDate = DateOnly.FromDateTime(domainEvent.DateGenerated.DateTime);
            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> CreateStatement(StatementCreatedEvent domainEvent,
                                                  CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            StatementHeader header = new StatementHeader
            {
                MerchantId = domainEvent.MerchantId,
                StatementCreatedDateTime = domainEvent.StatementDate,
                StatementCreatedDate = DateOnly.FromDateTime(domainEvent.StatementDate.Date),
                StatementId = domainEvent.MerchantStatementId
            };

            await context.StatementHeaders.AddAsync(header, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }
        
        public async Task<Result> AddFile(FileCreatedEvent domainEvent,
                              CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            File file = new File
            {
                EstateId = domainEvent.EstateId,
                MerchantId = domainEvent.MerchantId,
                FileImportLogId = domainEvent.FileImportLogId,
                UserId = domainEvent.UserId,
                FileId = domainEvent.FileId,
                FileProfileId = domainEvent.FileProfileId,
                FileLocation = domainEvent.FileLocation,
                FileReceivedDateTime = domainEvent.FileReceivedDateTime,
                FileReceivedDate = DateOnly.FromDateTime(domainEvent.FileReceivedDateTime.Date)
            };

            await context.Files.AddAsync(file, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddFileImportLog(ImportLogCreatedEvent domainEvent,
                                           CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            FileImportLog fileImportLog = new FileImportLog
            {
                EstateId = domainEvent.EstateId,
                FileImportLogId = domainEvent.FileImportLogId,
                ImportLogDateTime = domainEvent.ImportLogDateTime,
                ImportLogDate = DateOnly.FromDateTime(domainEvent.ImportLogDateTime.Date)
            };

            await context.FileImportLogs.AddAsync(fileImportLog, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddFileLineToFile(FileLineAddedEvent domainEvent,
                                            CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            FileLine fileLine = new FileLine
            {
                FileId = domainEvent.FileId,
                LineNumber = domainEvent.LineNumber,
                FileLineData = domainEvent.FileLine,
                Status = "P" // Pending
            };

            await context.FileLines.AddAsync(fileLine, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddFileToImportLog(FileAddedToImportLogEvent domainEvent,
                                             CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            FileImportLogFile fileImportLogFile = new FileImportLogFile
            {
                MerchantId = domainEvent.MerchantId,
                FileImportLogId = domainEvent.FileImportLogId,
                FileId = domainEvent.FileId,
                FilePath = domainEvent.FilePath,
                FileProfileId = domainEvent.FileProfileId,
                FileUploadedDateTime = domainEvent.FileUploadedDateTime,
                FileUploadedDate = DateOnly.FromDateTime(domainEvent.FileUploadedDateTime.Date),
                OriginalFileName = domainEvent.OriginalFileName,
                UserId = domainEvent.UserId
            };

            await context.FileImportLogFiles.AddAsync(fileImportLogFile, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> UpdateFileAsComplete(FileProcessingCompletedEvent domainEvent,
                                           CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var getFileResult = await context.LoadFile(domainEvent.FileId, cancellationToken);
            if (getFileResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getFileResult);

            var file = getFileResult.Data;
            file.IsCompleted = true;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateFileLine(FileLineProcessingSuccessfulEvent domainEvent,
                                         CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            return await this.UpdateFileLineStatus(context,
                                            domainEvent.FileId,
                                            domainEvent.LineNumber,
                                            domainEvent.TransactionId,
                                            "S",
                                            cancellationToken);
        }

        public async Task<Result> UpdateFileLine(FileLineTransactionDispatchFailedEvent domainEvent,
                                                 CancellationToken cancellationToken) {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            return await this.UpdateFileLineStatus(context,
                domainEvent.FileId,
                domainEvent.LineNumber,
                Guid.Empty,
                "D",
                cancellationToken);
        }

        private async Task<Result> UpdateFileLineStatus(EstateManagementContext context,
                                                        Guid fileId,
                                                        Int32 lineNumber,
                                                        Guid transactionId,
                                                        String newStatus,
                                                        CancellationToken cancellationToken)
        {
            FileLine fileLine = await context.FileLines.SingleOrDefaultAsync(f => f.FileId == fileId && f.LineNumber == lineNumber, cancellationToken: cancellationToken);

            if (fileLine == null)
            {
                return new Error(ErrorType.NotFound, $"FileLine number {lineNumber} in File Id {fileId} not found");
            }

            fileLine.Status = newStatus;
            fileLine.TransactionId = transactionId;

            return await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Result> UpdateFileLine(FileLineProcessingFailedEvent domainEvent,
                                         CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            return await this.UpdateFileLineStatus(context,
                domainEvent.FileId,
                domainEvent.LineNumber,
                domainEvent.TransactionId,
                                            "F",
                                            cancellationToken);
        }

        public async Task<Result> UpdateFileLine(FileLineProcessingIgnoredEvent domainEvent,
                                         CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            return await this.UpdateFileLineStatus(context,
                                            domainEvent.FileId,
                                            domainEvent.LineNumber,
                                            Guid.Empty,
                                            "I",
                                            cancellationToken);
        }

        public async Task<Result> AddPendingMerchantFeeToSettlement(SettlementDomainEvents.MerchantFeeAddedPendingSettlementEvent domainEvent,
                                                                    CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            MerchantSettlementFee merchantSettlementFee = new MerchantSettlementFee
            {
                SettlementId = domainEvent.SettlementId,
                CalculatedValue = domainEvent.CalculatedValue,
                FeeCalculatedDateTime = domainEvent.FeeCalculatedDateTime,
                ContractProductTransactionFeeId = domainEvent.FeeId,
                FeeValue = domainEvent.FeeValue,
                IsSettled = false,
                MerchantId = domainEvent.MerchantId,
                TransactionId = domainEvent.TransactionId
            };

            await context.MerchantSettlementFees.AddAsync(merchantSettlementFee, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result<SettlementModel>> GetSettlement(Guid estateId,
                                                             Guid merchantId,
                                                             Guid settlementId,
                                                             CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, estateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            IQueryable<SettlementView> query = context.SettlementsView.Where(t => t.EstateId == estateId && t.SettlementId == settlementId
                                                                             && t.MerchantId == merchantId).AsQueryable();

            var result = query.AsEnumerable().GroupBy(t => new {
                t.SettlementId,
                t.SettlementDate,
                t.IsCompleted
            }).SingleOrDefault();

            if (result == null)
                return new Error(ErrorType.NotFound, $"Settlement with Id {settlementId} not found");

            SettlementModel model = new SettlementModel
            {
                SettlementDate = result.Key.SettlementDate,
                SettlementId = result.Key.SettlementId,
                NumberOfFeesSettled = result.Count(),
                ValueOfFeesSettled = result.Sum(x => x.CalculatedValue),
                IsCompleted = result.Key.IsCompleted
            };

            result.ToList().ForEach(f => model.SettlementFees.Add(new SettlementFeeModel
            {
                SettlementDate = f.SettlementDate,
                SettlementId = f.SettlementId,
                CalculatedValue = f.CalculatedValue,
                MerchantId = f.MerchantId,
                MerchantName = f.MerchantName,
                FeeDescription = f.FeeDescription,
                IsSettled = f.IsSettled,
                TransactionId = f.TransactionId,
                OperatorIdentifier = f.OperatorIdentifier
            }));

            return Results.Ok(model);
        }

        public async Task<Result<List<SettlementModel>>> GetSettlements(Guid estateId,
                                                                        Guid? merchantId,
                                                                        String startDate,
                                                                        String endDate,
                                                                        CancellationToken cancellationToken)
        {
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, estateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            DateTimeOffset queryStartDate = DateTimeOffset.ParseExact(startDate, "yyyyMMdd", null);
            DateTimeOffset queryEndDate = DateTimeOffset.ParseExact(endDate, "yyyyMMdd", null);

            IQueryable<SettlementView> query = context.SettlementsView.Where(t => t.EstateId == estateId &&
                                                                                  t.SettlementDate >= queryStartDate.Date && t.SettlementDate <= queryEndDate.Date)
                                                      .AsQueryable();

            if (merchantId.HasValue)
            {
                query = query.Where(t => t.MerchantId == merchantId);
            }

            var settlementRows = await query.GroupBy(t => new
            {
                t.SettlementId,
                t.SettlementDate,
                t.IsCompleted
            }).Select(t => new
            {
                SettlementId = t.Key.SettlementId,
                SettlementDate = t.Key.SettlementDate,
                NumberOfFeesSettled = t.Count(),
                ValueOfFeesSettled = t.Sum(x => x.CalculatedValue),
                IsCompleted = t.Key.IsCompleted
            }).OrderByDescending(t => t.SettlementDate)
                                                      .ToListAsync(cancellationToken);

            List<SettlementModel> result = settlementRows.Select(t => new SettlementModel
            {
                SettlementId = t.SettlementId,
                SettlementDate = new DateTimeOffset(DateTime.SpecifyKind(t.SettlementDate, DateTimeKind.Unspecified), TimeSpan.Zero),
                NumberOfFeesSettled = t.NumberOfFeesSettled,
                ValueOfFeesSettled = t.ValueOfFeesSettled,
                IsCompleted = t.IsCompleted
            }).ToList();

            return Results.Ok(result);
        }

        public async Task<Result> RecordTransactionTimings(TransactionDomainEvents.TransactionTimingsAddedToTransactionEvent domainEvent,
                                                           CancellationToken cancellationToken) {
            // Calculate the timings for the transaction
            TimeSpan totalTime = domainEvent.TransactionCompletedDateTime.Subtract(domainEvent.TransactionStartedDateTime);
            // Calculate the timings for the operator communications
            TimeSpan operatorCommunicationsTime = domainEvent.OperatorCommunicationsCompletedEvent?.Subtract(domainEvent.OperatorCommunicationsStartedEvent ?? DateTime.MinValue) ?? TimeSpan.Zero;
            // Calculate the timings for the transaction without operator timings
            TimeSpan transactionTime = totalTime.Subtract(operatorCommunicationsTime);

            // Load this information to the database
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            TransactionTimings timings = new() {
                TransactionStartedDateTime = domainEvent.TransactionStartedDateTime,
                TransactionCompletedDateTime = domainEvent.TransactionCompletedDateTime,
                OperatorCommunicationsCompletedDateTime = domainEvent.OperatorCommunicationsCompletedEvent,
                OperatorCommunicationsStartedDateTime = domainEvent.OperatorCommunicationsStartedEvent,
                TransactionId = domainEvent.TransactionId,
                OperatorCommunicationsDurationInMilliseconds = operatorCommunicationsTime.TotalMilliseconds,
                TotalTransactionInMilliseconds = totalTime.TotalMilliseconds,
                TransactionProcessingDurationInMilliseconds = transactionTime.TotalMilliseconds
            };
            await context.TransactionTimings.AddAsync(timings, cancellationToken);
            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddTransactionToStatement(MerchantStatementForDateDomainEvents.TransactionAddedToStatementForDateEvent domainEvent,
                                                            CancellationToken cancellationToken) {
            // Load this information to the database
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            // Find the corresponding transaction
            Result<Transaction> transactionResult = await context.LoadTransaction(domainEvent, cancellationToken);
            if (transactionResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(transactionResult);

            Transaction transaction = transactionResult.Data;

            Result<Operator> operatorResult = await context.LoadOperator(transaction.OperatorId, cancellationToken);
            if (operatorResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(operatorResult);
            Operator @operator = operatorResult.Data;

            StatementLine line = new StatementLine
            {
                StatementId = domainEvent.MerchantStatementId,
                ActivityDateTime = domainEvent.TransactionDateTime,
                ActivityDate = DateOnly.FromDateTime(domainEvent.TransactionDateTime.Date),
                ActivityDescription = $"{@operator.Name} Transaction",
                ActivityType = 1, // Transaction
                TransactionId = domainEvent.TransactionId,
                OutAmount = domainEvent.TransactionValue
            };

            await context.StatementLines.AddAsync(line, cancellationToken);
            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddSettledFeeToStatement(MerchantStatementForDateDomainEvents.SettledFeeAddedToStatementForDateEvent domainEvent,
                                                           CancellationToken cancellationToken)
        {
            // Load this information to the database
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            // Find the corresponding transaction
            var getTransactionResult = await context.LoadTransaction(domainEvent, cancellationToken);
            if (getTransactionResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(getTransactionResult);
            var transaction = getTransactionResult.Data;

            Result<Operator> operatorResult = await context.LoadOperator(transaction.OperatorId, cancellationToken);
            if (operatorResult.IsSuccess() == false)
                return ResultHelpers.CreateFailure(operatorResult);
            var @operator = operatorResult.Data;

            StatementLine line = new StatementLine
            {
                StatementId = domainEvent.MerchantStatementId,
                ActivityDateTime = domainEvent.SettledDateTime,
                ActivityDate = DateOnly.FromDateTime(domainEvent.SettledDateTime.Date),
                ActivityDescription = $"{@operator.Name} Transaction Fee",
                ActivityType = 2, // Transaction Fee
                TransactionId = domainEvent.TransactionId,
                InAmount = domainEvent.SettledValue
            };

            await context.StatementLines.AddAsync(line, cancellationToken);

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> AddEstateOperator(EstateDomainEvents.OperatorAddedToEstateEvent domainEvent,
                                                    CancellationToken cancellationToken) {
            // Load this information to the database
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var estateOperator = await context.EstateOperators.SingleOrDefaultAsync(eo => eo.EstateId == domainEvent.EstateId && eo.OperatorId == domainEvent.OperatorId, cancellationToken);

            if (estateOperator == null) {
                await context.EstateOperators.AddAsync(new EstateOperator { EstateId = domainEvent.EstateId, OperatorId = domainEvent.OperatorId }, cancellationToken);
            }
            else {
                // Re-enable the record
                estateOperator.IsDeleted = null;
            }

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }

        public async Task<Result> RemoveOperatorFromEstate(EstateDomainEvents.OperatorRemovedFromEstateEvent domainEvent,
                                                           CancellationToken cancellationToken) {
            // Load this information to the database
            using ResolvedDbContext<EstateManagementContext>? resolvedContext = this.Resolver.Resolve(EstateManagementDatabaseName, domainEvent.EstateId.ToString());
            await using EstateManagementContext context = resolvedContext.Context;

            var estateOperator = await context.EstateOperators.SingleOrDefaultAsync(eo => eo.EstateId == domainEvent.EstateId && eo.OperatorId == domainEvent.OperatorId, cancellationToken);

            if (estateOperator == null) {
                await context.EstateOperators.AddAsync(new EstateOperator { EstateId = domainEvent.EstateId, OperatorId = domainEvent.OperatorId, IsDeleted = true}, cancellationToken);
            }
            else
            {
                // delete the record
                estateOperator.IsDeleted = true;
            }

            return await context.SaveChangesWithDuplicateHandling(cancellationToken);
        }
    }
}


public static class AsyncExecutor
{
    public static async Task<Result<T>> ExecuteSafeAsync<T>(Func<CancellationToken, Task<Result<T>>> func, CancellationToken cancellationToken)
    {
        try
        {
            return await func(cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError("Error executing async operation. Details [{Details}]", ExceptionDiagnostics.Describe(ex));
            return new Error(ErrorType.Failure, ex.Message);
        }
    }

    public static async Task<Result> ExecuteSafeAsync(Func<CancellationToken, Task<Result>> func, CancellationToken cancellationToken)
    {
        try
        {
            return await func(cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError("Error executing async operation. Details [{Details}]", ExceptionDiagnostics.Describe(ex));
            return new Error(ErrorType.Failure, ex.Message);
        }
    }
}
