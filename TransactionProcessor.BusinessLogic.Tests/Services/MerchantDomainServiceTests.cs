using Microsoft.Extensions.Configuration;
using Imposter;
using Imposter.Abstractions;
using SecurityService.Client;
using TransactionProcessing.Pagination;
using SecurityService.DataTransferObjects;
using TransactionProcessing.Shared.DomainDrivenDesign.EventSourcing;
using TransactionProcessing.Shared.EventStore.Aggregate;
using TransactionProcessing.Shared.EventStore.EventStore;
using TransactionProcessing.Shared.General;
using TransactionProcessing.Shared.Logger;
using TransactionProcessing.Shared.Serialisation;
using Shouldly;
using TransactionProcessing.UnionResults;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TransactionProcessor.Aggregates;
using TransactionProcessor.BusinessLogic.Requests;
using TransactionProcessor.BusinessLogic.Services;
using TransactionProcessor.DomainEvents;
using TransactionProcessor.DataTransferObjects.Requests.Merchant;
using TransactionProcessor.Models.Contract;
using TransactionProcessor.Models.Merchant;
using TransactionProcessor.Testing;
using Xunit;
using AssignOperatorRequest = TransactionProcessor.DataTransferObjects.Requests.Merchant.AssignOperatorRequest;

namespace TransactionProcessor.BusinessLogic.Tests.Services;

public class MerchantDomainServiceTests {
        private static PagedResponse<UserResponse> UserPage(IReadOnlyList<UserResponse> items) => new(items, 1, 100, items.Count, 1);

    private readonly IAggregateServiceImposter AggregateService;
    
    private readonly ISecurityServiceClientImposter SecurityServiceClient;

    private readonly MerchantDomainService DomainService;
    private readonly IEventStoreContextImposter EventStoreContext;

    public MerchantDomainServiceTests() {
        StringSerialiser.Initialise(new SystemTextJsonSerializer(new JsonSerializerOptions()));
        IConfigurationRoot configurationRoot =
            new ConfigurationBuilder().AddInMemoryCollection(TestData.DefaultAppSettings).Build();
        ConfigurationReader.Initialise(configurationRoot);

        Logger.Initialise(new NullLogger());

        

        this.AggregateService = new();
        this.SecurityServiceClient = new();
        this.SecurityServiceClient
            .GetToken(Arg<String>.Any(), Arg<String>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.GetTokenResponse()));
        this.EventStoreContext = new();
        Func<IAggregateService> aggregateServiceResolver = () => this.AggregateService.Instance();
        this.DomainService = new MerchantDomainService(aggregateServiceResolver,
            this.SecurityServiceClient.Instance(), this.EventStoreContext.Instance());
    }

    [Theory]
    [InlineData(DataTransferObjects.Responses.Merchant.SettlementSchedule.Immediate)]
    [InlineData(DataTransferObjects.Responses.Merchant.SettlementSchedule.Monthly)]
    [InlineData(DataTransferObjects.Responses.Merchant.SettlementSchedule.Weekly)]
    public async Task MerchantDomainService_CreateMerchant_MerchantIsCreated(
        DataTransferObjects.Responses.Merchant.SettlementSchedule settlementSchedule) {
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        MerchantCommands.CreateMerchantCommand command = TestData.Commands.CreateMerchantCommand;

        command.RequestDto.SettlementSchedule = settlementSchedule;

        Result<Guid> result = await this.DomainService.CreateMerchant(command, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task MerchantDomainService_CreateMerchant_NameIsMissing_ResultIsInvalid(String merchantName) {
        MerchantCommands.CreateMerchantCommand command = new(TestData.EstateId, new CreateMerchantRequest { Name = merchantName });

        Result<Guid> result = await this.DomainService.CreateMerchant(command, TestContext.Current.CancellationToken);

        result.GetErrors()[0].ErrorType.ShouldBe(ErrorType.Validation);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void CreateMerchantRequest_NameIsMissing_ValidationFails(String merchantName) {
        CreateMerchantRequest request = new() { Name = merchantName };
        List<ValidationResult> validationResults = new();

        Boolean isValid = Validator.TryValidateObject(request,
            new ValidationContext(request), validationResults, validateAllProperties: true);

        isValid.ShouldBeFalse();
        validationResults.ShouldContain(result => result.MemberNames.Contains(nameof(CreateMerchantRequest.Name)));
    }
    
    [Fact]
    public async Task MerchantDomainService_CreateMerchant_AlreadyCreated_MerchantIsCreated() {
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        Result<Guid> result =
            await this.DomainService.CreateMerchant(TestData.Commands.CreateMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
        result = await this.DomainService.CreateMerchant(TestData.Commands.CreateMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchant_EstateNotFound_ErrorThrown() {
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        Result<Guid> result =
            await this.DomainService.CreateMerchant(TestData.Commands.CreateMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AssignOperatorToMerchant_OperatorAssigned() {
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService.GetLatest<OperatorAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedOperatorAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EstateAggregateWithOperator()));

        Result result =
            await this.DomainService.AssignOperatorToMerchant(TestData.Commands.AssignOperatorToMerchantCommand,
                TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_AssignOperatorToMerchant_MerchantNotCreated_ErrorThrown() {
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EstateAggregateWithOperator()));

        Result result = await this.DomainService.AssignOperatorToMerchant(TestData.Commands.AssignOperatorToMerchantCommand,
            TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AssignOperatorToMerchant_EstateNotCreated_ErrorThrown() {
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        var result = await this.DomainService.AssignOperatorToMerchant(TestData.Commands.AssignOperatorToMerchantCommand,
                TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AssignOperatorToMerchant_OperatorNotFoundForEstate_ErrorThrown() {
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        var result = await this.DomainService.AssignOperatorToMerchant(TestData.Commands.AssignOperatorToMerchantCommand,
                TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    // TODO: Reintroduce when we have an Operator Aggregate
    // https://github.com/TransactionProcessing/EstateManagement/issues/558
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task MerchantDomainService_AssignOperatorToMerchant_OperatorRequiresMerchantNumber_MerchantNumberNotSet_ErrorThrown(
            String merchantNumber) {
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());
        this.AggregateService.GetLatest<OperatorAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedOperatorAggregate()));

        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EstateAggregateWithOperator()));

        MerchantCommands.AssignOperatorToMerchantCommand command = new(TestData.EstateId, TestData.MerchantId,
            new DataTransferObjects.Requests.Merchant.AssignOperatorRequest() {
                MerchantNumber = merchantNumber,
                OperatorId = TestData.OperatorId,
                TerminalNumber = TestData.TerminalNumber
            });

        var result = await this.DomainService.AssignOperatorToMerchant(command, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    // TODO: Reintroduce when we have an Operator Aggregate
    // https://github.com/TransactionProcessing/EstateManagement/issues/558
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task MerchantDomainService_AssignOperatorToMerchant_OperatorRequiresTerminalNumber_TerminalNumberNotSet_ErrorThrown(
            String terminalNumber) {
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());
        this.AggregateService.GetLatest<OperatorAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedOperatorAggregate()));

        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EstateAggregateWithOperator()));

        MerchantCommands.AssignOperatorToMerchantCommand command = new(TestData.EstateId, TestData.MerchantId,
            new AssignOperatorRequest() {
                MerchantNumber = TestData.MerchantNumber,
                OperatorId = TestData.OperatorId,
                TerminalNumber = terminalNumber
            });

        var result = await this.DomainService.AssignOperatorToMerchant(command, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchantUser_MerchantUserIsCreated() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EstateAggregateWithOperator()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.SecurityServiceClient
            .CreateUser(Arg<String>.Any(), Arg<CreateUserRequest>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());
        this.SecurityServiceClient
            .GetUsers(Arg<String>.Any(), Arg<String>.Any(), Arg<CancellationToken>.Any(), Arg<Int32>.Any(), Arg<Int32>.Any())
            .ReturnsAsync(Results.Ok(UserPage(new List<UserResponse>() {
                new UserResponse {
                    UserId = "FA077CE3-B915-4048-88E3-9B500699317F"
                }
            })));

        var result = await this.DomainService.CreateMerchantUser(TestData.Commands.CreateMerchantUserCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchantUser_EstateNotCreated_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.SecurityServiceClient
            .CreateUser(Arg<String>.Any(), Arg<CreateUserRequest>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.CreateMerchantUser(TestData.Commands.CreateMerchantUserCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchantUser_MerchantNotCreated_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(new MerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.SecurityServiceClient
            .CreateUser(Arg<String>.Any(), Arg<CreateUserRequest>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.CreateMerchantUser(TestData.Commands.CreateMerchantUserCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchantUser_ErrorCreatingUser_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.SecurityServiceClient
            .CreateUser(Arg<String>.Any(), Arg<CreateUserRequest>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.CreateMerchantUser(TestData.Commands.CreateMerchantUserCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchantUser_ErrorGettingUsers_ErrorThrown()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.SecurityServiceClient
            .CreateUser(Arg<String>.Any(), Arg<CreateUserRequest>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());
        this.SecurityServiceClient
            .GetUsers(Arg<String>.Any(), Arg<String>.Any(), Arg<CancellationToken>.Any(), Arg<Int32>.Any(), Arg<Int32>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.CreateMerchantUser(TestData.Commands.CreateMerchantUserCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact] 
    public async Task MerchantDomainService_CreateMerchantUser_UserInListIsNull_ErrorThrown()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.SecurityServiceClient
            .CreateUser(Arg<String>.Any(), Arg<CreateUserRequest>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());
        this.SecurityServiceClient
            .GetUsers(Arg<String>.Any(), Arg<String>.Any(), Arg<CancellationToken>.Any(), Arg<Int32>.Any(), Arg<Int32>.Any())
            .ReturnsAsync(Results.Ok(UserPage(new List<UserResponse> {
                null
            })));

        var result = await this.DomainService.CreateMerchantUser(TestData.Commands.CreateMerchantUserCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddDeviceToMerchant_MerchantDeviceIsAdded() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.AddDeviceToMerchant(TestData.Commands.AddMerchantDeviceCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_AddDeviceToMerchant_EstateNotCreated_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.AddDeviceToMerchant(TestData.Commands.AddMerchantDeviceCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddDeviceToMerchant_MerchantNotCreated_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.AddDeviceToMerchant(TestData.Commands.AddMerchantDeviceCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantDeposit_DepositIsMade()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        this.AggregateService
            .GetLatest<MerchantDepositListAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantDepositListAggregate()));
        this.AggregateService
            .Save(Arg<MerchantDepositListAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.MakeMerchantDeposit(TestData.Commands.MakeMerchantDepositCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantDeposit_DuplicateDeposit_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        this.AggregateService
            .GetLatest<MerchantDepositListAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantDepositListAggregateWithDeposit()));
        this.AggregateService
            .Save(Arg<MerchantDepositListAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.MakeMerchantDeposit(TestData.Commands.MakeMerchantDepositCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantDeposit_GetDepositListFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        this.AggregateService
            .GetLatest<MerchantDepositListAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.MakeMerchantDeposit(TestData.Commands.MakeMerchantDepositCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantDeposit_DepositListSaveFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        this.AggregateService
            .GetLatest<MerchantDepositListAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantDepositListAggregate()));
        this.AggregateService
            .Save(Arg<MerchantDepositListAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.MakeMerchantDeposit(TestData.Commands.MakeMerchantDepositCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantDeposit_EstateNotCreated_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        var result = await this.DomainService.MakeMerchantDeposit(TestData.Commands.MakeMerchantDepositCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantDeposit_MerchantNotCreated_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));

        var result = await this.DomainService.MakeMerchantDeposit(TestData.Commands.MakeMerchantDepositCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantDeposit_NoDepositsYet_DepositIsMade() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
       
        this.AggregateService
            .GetLatest<MerchantDepositListAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantDepositListAggregate));
        this.AggregateService
            .Save(Arg<MerchantDepositListAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.MakeMerchantDeposit(TestData.Commands.MakeMerchantDepositCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_SwapMerchantDevice_MerchantDeviceSwapped() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantAggregateWithDevice()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.SwapMerchantDevice(TestData.Commands.SwapMerchantDeviceCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_SwapMerchantDevice_MerchantNotCreated_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.SwapMerchantDevice(TestData.Commands.SwapMerchantDeviceCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_SwapMerchantDevice_EstateNotCreated_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantAggregateWithDevice()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        Result result = await this.DomainService.SwapMerchantDevice(TestData.Commands.SwapMerchantDeviceCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantOpeningHours_Success()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.UpdateMerchantOpeningHours(TestData.Commands.UpdateMerchantOpeningHoursCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantOpeningHours_MerchantNotCreated_ErrorThrown()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));

        var result = await this.DomainService.UpdateMerchantOpeningHours(TestData.Commands.UpdateMerchantOpeningHoursCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantOpeningHours_EstateNotCreated_ErrorThrown()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        var result = await this.DomainService.UpdateMerchantOpeningHours(TestData.Commands.UpdateMerchantOpeningHoursCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchantSchedule_Success()
    {
        MerchantScheduleAggregate? savedSchedule = null;
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        this.AggregateService.GetLatest<MerchantScheduleAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantScheduleAggregate()));

        this.AggregateService
            .Save(Arg<MerchantScheduleAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.CreateMerchantSchedule(TestData.Commands.CreateMerchantScheduleCommand, TestContext.Current.CancellationToken);

        result.IsSuccess().ShouldBeTrue();
        this.AggregateService.Save(Arg<MerchantScheduleAggregate>.Is(aggregate =>
        {
            savedSchedule = aggregate;
            return true;
        }), Arg<CancellationToken>.Any()).Called(Count.Once());
        savedSchedule.ShouldNotBeNull();
        savedSchedule!.IsCreated.ShouldBeTrue();
        savedSchedule.Year.ShouldBe(TestData.MerchantScheduleYear);
        savedSchedule.GetSchedule().Months.Single().Month.ShouldBe(1);
        savedSchedule.GetSchedule().Months.Single().ClosedDays.ShouldBe(new[] { 1, 26 });
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchantSchedule_GetEstateFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.CreateMerchantSchedule(TestData.Commands.CreateMerchantScheduleCommand, TestContext.Current.CancellationToken);

        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchantSchedule_GetMerchantFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.CreateMerchantSchedule(TestData.Commands.CreateMerchantScheduleCommand, TestContext.Current.CancellationToken);

        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchantSchedule_GetScheduleFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService.GetLatest<MerchantScheduleAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.CreateMerchantSchedule(TestData.Commands.CreateMerchantScheduleCommand, TestContext.Current.CancellationToken);

        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchantSchedule_SaveFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        this.AggregateService.GetLatest<MerchantScheduleAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantScheduleAggregate()));

        this.AggregateService
            .Save(Arg<MerchantScheduleAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.CreateMerchantSchedule(TestData.Commands.CreateMerchantScheduleCommand, TestContext.Current.CancellationToken);

        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantSchedule_Success()
    {
        MerchantScheduleAggregate? savedSchedule = null;
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        this.AggregateService.GetLatest<MerchantScheduleAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantScheduleAggregate()));

        this.AggregateService
            .Save(Arg<MerchantScheduleAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.UpdateMerchantSchedule(TestData.Commands.UpdateMerchantScheduleCommand, TestContext.Current.CancellationToken);

        result.IsSuccess().ShouldBeTrue();
        this.AggregateService.Save(Arg<MerchantScheduleAggregate>.Is(aggregate =>
        {
            savedSchedule = aggregate;
            return true;
        }), Arg<CancellationToken>.Any()).Called(Count.Once());
        savedSchedule.ShouldNotBeNull();
        savedSchedule!.GetSchedule().Months.Any(month => month.Month == 2 && month.ClosedDays.SequenceEqual(new[] { 14 })).ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantSchedule_GetEstateFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.UpdateMerchantSchedule(TestData.Commands.UpdateMerchantScheduleCommand, TestContext.Current.CancellationToken);

        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantSchedule_GetMerchantFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.UpdateMerchantSchedule(TestData.Commands.UpdateMerchantScheduleCommand, TestContext.Current.CancellationToken);

        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantSchedule_GetScheduleFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService.GetLatest<MerchantScheduleAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.UpdateMerchantSchedule(TestData.Commands.UpdateMerchantScheduleCommand, TestContext.Current.CancellationToken);

        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantSchedule_ScheduleNotCreated_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService.GetLatest<MerchantScheduleAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantScheduleAggregate()));

        var result = await this.DomainService.UpdateMerchantSchedule(TestData.Commands.UpdateMerchantScheduleCommand, TestContext.Current.CancellationToken);

        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantSchedule_SaveFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        this.AggregateService.GetLatest<MerchantScheduleAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantScheduleAggregate()));

        this.AggregateService
            .Save(Arg<MerchantScheduleAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.UpdateMerchantSchedule(TestData.Commands.UpdateMerchantScheduleCommand, TestContext.Current.CancellationToken);

        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantWithdrawal_WithdrawalIsMade() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
       
        this.AggregateService
            .GetLatest<MerchantDepositListAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantDepositListAggregate()));
        this.AggregateService
            .Save(Arg<MerchantDepositListAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.SecurityServiceClient
            .GetToken(Arg<String>.Any(), Arg<String>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.GetTokenResponse()));

        this.EventStoreContext.GetPartitionStateFromProjection(Arg<String>.Any(), Arg<String>.Any(), Arg<CancellationToken>.Any()).ReturnsAsync(Results.Ok<String>(StringSerialiser.Serialise(TestData.MerchantBalanceProjectionState)));

        var result = await this.DomainService.MakeMerchantWithdrawal(TestData.Commands.MakeMerchantWithdrawalCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantWithdrawal_DuplicateWithdrawal_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        this.AggregateService
            .GetLatest<MerchantDepositListAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantDepositListAggregateWithWithdrawal()));
        this.AggregateService
            .Save(Arg<MerchantDepositListAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.SecurityServiceClient
            .GetToken(Arg<String>.Any(), Arg<String>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.GetTokenResponse()));

        this.EventStoreContext.GetPartitionStateFromProjection(Arg<String>.Any(), Arg<String>.Any(), Arg<CancellationToken>.Any()).ReturnsAsync(Results.Ok<String>(StringSerialiser.Serialise(TestData.MerchantBalanceProjectionState)));

        var result = await this.DomainService.MakeMerchantWithdrawal(TestData.Commands.MakeMerchantWithdrawalCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantWithdrawal_GetDepositListFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        this.AggregateService
            .GetLatest<MerchantDepositListAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.MakeMerchantWithdrawal(TestData.Commands.MakeMerchantWithdrawalCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantWithdrawal_EstateNotCreated_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        
        var result = await this.DomainService.MakeMerchantWithdrawal(TestData.Commands.MakeMerchantWithdrawalCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantWithdrawal_MerchantNotCreated_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));

        var result = await this.DomainService.MakeMerchantWithdrawal(TestData.Commands.MakeMerchantWithdrawalCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantWithdrawal_MerchantDepositListNotCreated_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        this.AggregateService
            .GetLatest<MerchantDepositListAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantDepositListAggregate));
        
        var result = await this.DomainService.MakeMerchantWithdrawal(TestData.Commands.MakeMerchantWithdrawalCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantWithdrawal_NotEnoughFundsToWithdraw_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        this.AggregateService
            .GetLatest<MerchantDepositListAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantDepositListAggregate()));
        this.AggregateService
            .Save(Arg<MerchantDepositListAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.EventStoreContext.GetPartitionStateFromProjection(Arg<String>.Any(), Arg<String>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok<String>(StringSerialiser.Serialise(TestData.MerchantBalanceProjectionStateNoCredit)));

        var result = await this.DomainService.MakeMerchantWithdrawal(TestData.Commands.MakeMerchantWithdrawalCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantWithdrawal_InvalidBalanceProjection_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));

        this.AggregateService
            .GetLatest<MerchantDepositListAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantDepositListAggregate()));

        this.EventStoreContext.GetPartitionStateFromProjection(Arg<String>.Any(), Arg<String>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok<String>("null"));

        var result = await this.DomainService.MakeMerchantWithdrawal(TestData.Commands.MakeMerchantWithdrawalCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddContractToMerchant_ContractAdded() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());
        this.AggregateService.Get<ContractAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(
                Results.Ok(TestData.Aggregates.CreatedContractAggregateWithAProductAndTransactionFee(CalculationType.Fixed,
                    FeeType.Merchant)));

        var result = await this.DomainService.AddContractToMerchant(TestData.Commands.AddMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_AddContractToMerchant_ContractNotCreated_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());
        this.AggregateService.Get<ContractAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyContractAggregate()));

        var result = await this.DomainService.AddContractToMerchant(TestData.Commands.AddMerchantContractCommand, TestContext.Current.CancellationToken); 
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddContractToMerchant_GetContractFailed_ErrorThrown()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());
        this.AggregateService.Get<ContractAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.NotFound, "Not found"));

        var result = await this.DomainService.AddContractToMerchant(TestData.Commands.AddMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddContractToMerchant_MerchantNotCreated_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());
        this.AggregateService.Get<ContractAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedContractAggregateWithAProductAndTransactionFee(CalculationType.Fixed,
                    FeeType.Merchant)));

        var result = await this.DomainService.AddContractToMerchant(TestData.Commands.AddMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddContractToMerchant_EstateNotCreated_ErrorThrown() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());
        this.AggregateService.Get<ContractAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedContractAggregateWithAProductAndTransactionFee(CalculationType.Fixed,
                    FeeType.Merchant)));
        
        var result = await this.DomainService.AddContractToMerchant(TestData.Commands.AddMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Theory]
    [InlineData(DataTransferObjects.Responses.Merchant.SettlementSchedule.Immediate)]
    [InlineData(DataTransferObjects.Responses.Merchant.SettlementSchedule.Monthly)]
    [InlineData(DataTransferObjects.Responses.Merchant.SettlementSchedule.Weekly)]
    public async Task MerchantDomainService_UpdateMerchant_MerchantIsUpdated(
        DataTransferObjects.Responses.Merchant.SettlementSchedule settlementSchedule) {
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        MerchantCommands.UpdateMerchantCommand command = TestData.Commands.UpdateMerchantCommand;

        command.RequestDto.SettlementSchedule = settlementSchedule;

        var result = await this.DomainService.UpdateMerchant(command, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchant_ValidationError_ResultIsFailed()
    {
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        MerchantCommands.UpdateMerchantCommand command = TestData.Commands.UpdateMerchantCommand;

        var result = await this.DomainService.UpdateMerchant(command, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddMerchantAddress_AddressAdded() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.AddMerchantAddress(TestData.Commands.AddMerchantAddressCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_AddMerchantAddress_ValidationFailure_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.AddMerchantAddress(TestData.Commands.AddMerchantAddressCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantAddress_AddressUpdated() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.UpdateMerchantAddress(TestData.Commands.UpdateMerchantAddressCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantAddress_ValidationFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.UpdateMerchantAddress(TestData.Commands.UpdateMerchantAddressCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddMerchantContact_ContactAdded() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.AddMerchantContact(TestData.Commands.AddMerchantContactCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_AddMerchantContact_ValidationError_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.AddMerchantContact(TestData.Commands.AddMerchantContactCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantContact_ContactUpdated() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.UpdateMerchantContact(TestData.Commands.UpdateMerchantContactCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantContact_ValidationError_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.UpdateMerchantContact(TestData.Commands.UpdateMerchantContactCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveOperatorFromMerchant_OperatorRemoved() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantAggregateWithOperator()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.RemoveOperatorFromMerchant(TestData.Commands.RemoveOperatorFromMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveOperatorFromMerchant_ValidationFailed_ResultFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantAggregateWithOperator()));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.RemoveOperatorFromMerchant(TestData.Commands.RemoveOperatorFromMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveContractFromMerchant_ContractRemoved() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantAggregateWithEverything(SettlementSchedule.Immediate)));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.RemoveContractFromMerchant(TestData.Commands.RemoveMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveContractFromMerchant_ValidationFailed_ResultFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyEstateAggregate));

        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantAggregateWithEverything(SettlementSchedule.Immediate)));
        this.AggregateService
            .Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        var result = await this.DomainService.RemoveContractFromMerchant(TestData.Commands.RemoveMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchant_GetEstateFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.CreateMerchant(TestData.Commands.CreateMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchant_GetMerchantFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.CreateMerchant(TestData.Commands.CreateMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchant_SaveFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.CreateMerchant(TestData.Commands.CreateMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AssignOperatorToMerchant_GetEstateFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AssignOperatorToMerchant(TestData.Commands.AssignOperatorToMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AssignOperatorToMerchant_GetMerchantFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EstateAggregateWithOperator()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AssignOperatorToMerchant(TestData.Commands.AssignOperatorToMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AssignOperatorToMerchant_GetOperatorFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EstateAggregateWithOperator()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService.GetLatest<OperatorAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AssignOperatorToMerchant(TestData.Commands.AssignOperatorToMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AssignOperatorToMerchant_StateChangeFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EstateAggregateWithOperator()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantAggregateWithEverything(SettlementSchedule.Immediate)));
        this.AggregateService.GetLatest<OperatorAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedOperatorAggregate()));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AssignOperatorToMerchant(TestData.Commands.AssignOperatorToMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AssignOperatorToMerchant_SaveFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EstateAggregateWithOperator()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService.GetLatest<OperatorAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedOperatorAggregate()));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AssignOperatorToMerchant(TestData.Commands.AssignOperatorToMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchantUser_GetEstateFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.CreateMerchantUser(TestData.Commands.CreateMerchantUserCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchantUser_GetMerchantFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.CreateMerchantUser(TestData.Commands.CreateMerchantUserCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchantUser_SaveFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.SecurityServiceClient.CreateUser(Arg<String>.Any(), Arg<CreateUserRequest>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());
        this.SecurityServiceClient.GetUsers(Arg<String>.Any(), Arg<String>.Any(), Arg<CancellationToken>.Any(), Arg<Int32>.Any(), Arg<Int32>.Any())
            .ReturnsAsync(Results.Ok(UserPage(new List<UserResponse> { new UserResponse { UserId = "FA077CE3-B915-4048-88E3-9B500699317F" } })));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.CreateMerchantUser(TestData.Commands.CreateMerchantUserCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddDeviceToMerchant_GetEstateFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AddDeviceToMerchant(TestData.Commands.AddMerchantDeviceCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddDeviceToMerchant_GetMerchantFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AddDeviceToMerchant(TestData.Commands.AddMerchantDeviceCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddDeviceToMerchant_StateChangeFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantAggregateWithEverything(SettlementSchedule.Immediate)));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AddDeviceToMerchant(TestData.Commands.AddMerchantDeviceCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddDeviceToMerchant_SaveFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AddDeviceToMerchant(TestData.Commands.AddMerchantDeviceCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantDeposit_GetEstateFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.MakeMerchantDeposit(TestData.Commands.MakeMerchantDepositCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantDeposit_GetMerchantFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.MakeMerchantDeposit(TestData.Commands.MakeMerchantDepositCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_SwapMerchantDevice_GetEstateFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.SwapMerchantDevice(TestData.Commands.SwapMerchantDeviceCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_SwapMerchantDevice_GetMerchantFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.SwapMerchantDevice(TestData.Commands.SwapMerchantDeviceCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_SwapMerchantDevice_StateChangedFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantAggregateWithDevice()));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var command = TestData.Commands.SwapMerchantDeviceCommand with {
            DeviceIdentifier = String.Empty
        };

        var result = await this.DomainService.SwapMerchantDevice(command, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_SwapMerchantDevice_SaveFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantAggregateWithDevice()));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.SwapMerchantDevice(TestData.Commands.SwapMerchantDeviceCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantWithdrawal_GetEstateFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.MakeMerchantWithdrawal(TestData.Commands.MakeMerchantWithdrawalCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantWithdrawal_GetMerchantFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.MakeMerchantWithdrawal(TestData.Commands.MakeMerchantWithdrawalCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantWithdrawal_GetBalanceFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .GetLatest<MerchantDepositListAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantDepositListAggregate()));
        this.EventStoreContext.GetPartitionStateFromProjection(Arg<String>.Any(), Arg<String>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.MakeMerchantWithdrawal(TestData.Commands.MakeMerchantWithdrawalCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantWithdrawal_SaveFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .GetLatest<MerchantDepositListAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantDepositListAggregate()));
        this.EventStoreContext.GetPartitionStateFromProjection(Arg<String>.Any(), Arg<String>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok<String>(StringSerialiser.Serialise(TestData.MerchantBalanceProjectionState)));
        this.AggregateService.Save(Arg<MerchantDepositListAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.MakeMerchantWithdrawal(TestData.Commands.MakeMerchantWithdrawalCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddContractToMerchant_GetEstateFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AddContractToMerchant(TestData.Commands.AddMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddContractToMerchant_GetMerchantFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AddContractToMerchant(TestData.Commands.AddMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddContractToMerchant_StateChangeFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantAggregateWithEverything(SettlementSchedule.Immediate)));
        this.AggregateService.Get<ContractAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedContractAggregateWithAProductAndTransactionFee(CalculationType.Fixed, FeeType.Merchant)));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AddContractToMerchant(TestData.Commands.AddMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddContractToMerchant_SaveFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService.Get<ContractAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedContractAggregateWithAProductAndTransactionFee(CalculationType.Fixed, FeeType.Merchant)));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AddContractToMerchant(TestData.Commands.AddMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchant_GetEstateFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.UpdateMerchant(TestData.Commands.UpdateMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchant_GetMerchantFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.UpdateMerchant(TestData.Commands.UpdateMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchant_MerchantNotCreated_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));

        var result = await this.DomainService.UpdateMerchant(TestData.Commands.UpdateMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchant_SaveFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        MerchantCommands.UpdateMerchantCommand command = TestData.Commands.UpdateMerchantCommand;
        command.RequestDto.SettlementSchedule = DataTransferObjects.Responses.Merchant.SettlementSchedule.Immediate;

        var result = await this.DomainService.UpdateMerchant(command, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddMerchantAddress_GetEstateFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AddMerchantAddress(TestData.Commands.AddMerchantAddressCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddMerchantAddress_GetMerchantFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AddMerchantAddress(TestData.Commands.AddMerchantAddressCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddMerchantAddress_MerchantNotCreated_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));

        var result = await this.DomainService.AddMerchantAddress(TestData.Commands.AddMerchantAddressCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddMerchantAddress_SaveFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AddMerchantAddress(TestData.Commands.AddMerchantAddressCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantAddress_GetEstateFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.UpdateMerchantAddress(TestData.Commands.UpdateMerchantAddressCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantAddress_GetMerchantFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.UpdateMerchantAddress(TestData.Commands.UpdateMerchantAddressCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantAddress_MerchantNotCreated_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));

        var result = await this.DomainService.UpdateMerchantAddress(TestData.Commands.UpdateMerchantAddressCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantAddress_SaveFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.UpdateMerchantAddress(TestData.Commands.UpdateMerchantAddressCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddMerchantContact_GetEstateFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AddMerchantContact(TestData.Commands.AddMerchantContactCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddMerchantContact_GetMerchantFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AddMerchantContact(TestData.Commands.AddMerchantContactCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddMerchantContact_MerchantNotCreated_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));

        var result = await this.DomainService.AddMerchantContact(TestData.Commands.AddMerchantContactCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddMerchantContact_SaveFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.AddMerchantContact(TestData.Commands.AddMerchantContactCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantContact_GetEstateFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.UpdateMerchantContact(TestData.Commands.UpdateMerchantContactCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantContact_GetMerchantFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.UpdateMerchantContact(TestData.Commands.UpdateMerchantContactCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantContact_MerchantNotCreated_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));

        var result = await this.DomainService.UpdateMerchantContact(TestData.Commands.UpdateMerchantContactCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantContact_SaveFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.UpdateMerchantContact(TestData.Commands.UpdateMerchantContactCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveOperatorFromMerchant_GetEstateFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.RemoveOperatorFromMerchant(TestData.Commands.RemoveOperatorFromMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveOperatorFromMerchant_GetMerchantFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.RemoveOperatorFromMerchant(TestData.Commands.RemoveOperatorFromMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveOperatorFromMerchant_MerchantNotCreated_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));

        var result = await this.DomainService.RemoveOperatorFromMerchant(TestData.Commands.RemoveOperatorFromMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveOperatorFromMerchant_StateChangeFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantAggregateWithOperator()));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var command = TestData.Commands.RemoveOperatorFromMerchantCommand with { OperatorId = Guid.NewGuid() };

        var result = await this.DomainService.RemoveOperatorFromMerchant(command, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveOperatorFromMerchant_SaveFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantAggregateWithOperator()));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.RemoveOperatorFromMerchant(TestData.Commands.RemoveOperatorFromMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveContractFromMerchant_GetEstateFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.RemoveContractFromMerchant(TestData.Commands.RemoveMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveContractFromMerchant_GetMerchantFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.RemoveContractFromMerchant(TestData.Commands.RemoveMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveContractFromMerchant_MerchantNotCreated_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));

        var result = await this.DomainService.RemoveContractFromMerchant(TestData.Commands.RemoveMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveContractFromMerchant_StateChangeFailed_ResultIsFailed()
    {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantAggregateWithEverything(SettlementSchedule.Immediate)));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var command = TestData.Commands.RemoveMerchantContractCommand with { ContractId = Guid.NewGuid() };

        var result = await this.DomainService.RemoveContractFromMerchant(command, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveContractFromMerchant_SaveFailed_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.MerchantAggregateWithEverything(SettlementSchedule.Immediate)));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(new Error(ErrorType.Failure, "Test failure"));

        var result = await this.DomainService.RemoveContractFromMerchant(TestData.Commands.RemoveMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchant_NotSetSettlementSchedule_ResultIsFailed() {
        this.AggregateService.GetLatest<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.EmptyMerchantAggregate()));
        this.AggregateService.Save(Arg<MerchantAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));

        MerchantCommands.CreateMerchantCommand command = TestData.Commands.CreateMerchantCommand;
        command.RequestDto.SettlementSchedule = DataTransferObjects.Responses.Merchant.SettlementSchedule.NotSet;

        var result = await this.DomainService.CreateMerchant(command, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantDeposit_AutomaticDepositSource_DepositIsMade() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedEstateAggregate()));
        this.AggregateService.Get<MerchantAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantAggregate()));
        this.AggregateService
            .GetLatest<MerchantDepositListAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok(TestData.Aggregates.CreatedMerchantDepositListAggregate()));
        this.AggregateService
            .Save(Arg<MerchantDepositListAggregate>.Any(), Arg<CancellationToken>.Any())
            .ReturnsAsync(Results.Ok());

        MerchantCommands.MakeMerchantDepositCommand command = new(TestData.EstateId, TestData.MerchantId,
            TestData.MerchantDepositSourceAutomaticDTO, TestData.MakeMerchantDepositRequest);

        var result = await this.DomainService.MakeMerchantDeposit(command, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeTrue();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchant_ExceptionThrown_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ThrowsAsync(new Exception("Test exception"));

        var result = await this.DomainService.CreateMerchant(TestData.Commands.CreateMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AssignOperatorToMerchant_ExceptionThrown_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ThrowsAsync(new Exception("Test exception"));

        var result = await this.DomainService.AssignOperatorToMerchant(TestData.Commands.AssignOperatorToMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_CreateMerchantUser_ExceptionThrown_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ThrowsAsync(new Exception("Test exception"));

        var result = await this.DomainService.CreateMerchantUser(TestData.Commands.CreateMerchantUserCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddDeviceToMerchant_ExceptionThrown_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ThrowsAsync(new Exception("Test exception"));

        var result = await this.DomainService.AddDeviceToMerchant(TestData.Commands.AddMerchantDeviceCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantDeposit_ExceptionThrown_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ThrowsAsync(new Exception("Test exception"));

        var result = await this.DomainService.MakeMerchantDeposit(TestData.Commands.MakeMerchantDepositCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_SwapMerchantDevice_ExceptionThrown_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ThrowsAsync(new Exception("Test exception"));

        var result = await this.DomainService.SwapMerchantDevice(TestData.Commands.SwapMerchantDeviceCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_MakeMerchantWithdrawal_ExceptionThrown_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ThrowsAsync(new Exception("Test exception"));

        var result = await this.DomainService.MakeMerchantWithdrawal(TestData.Commands.MakeMerchantWithdrawalCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddContractToMerchant_ExceptionThrown_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ThrowsAsync(new Exception("Test exception"));

        var result = await this.DomainService.AddContractToMerchant(TestData.Commands.AddMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchant_ExceptionThrown_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ThrowsAsync(new Exception("Test exception"));

        var result = await this.DomainService.UpdateMerchant(TestData.Commands.UpdateMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddMerchantAddress_ExceptionThrown_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ThrowsAsync(new Exception("Test exception"));

        var result = await this.DomainService.AddMerchantAddress(TestData.Commands.AddMerchantAddressCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantAddress_ExceptionThrown_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ThrowsAsync(new Exception("Test exception"));

        var result = await this.DomainService.UpdateMerchantAddress(TestData.Commands.UpdateMerchantAddressCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_AddMerchantContact_ExceptionThrown_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ThrowsAsync(new Exception("Test exception"));

        var result = await this.DomainService.AddMerchantContact(TestData.Commands.AddMerchantContactCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_UpdateMerchantContact_ExceptionThrown_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ThrowsAsync(new Exception("Test exception"));

        var result = await this.DomainService.UpdateMerchantContact(TestData.Commands.UpdateMerchantContactCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveOperatorFromMerchant_ExceptionThrown_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ThrowsAsync(new Exception("Test exception"));

        var result = await this.DomainService.RemoveOperatorFromMerchant(TestData.Commands.RemoveOperatorFromMerchantCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }

    [Fact]
    public async Task MerchantDomainService_RemoveContractFromMerchant_ExceptionThrown_ResultIsFailed() {
        this.AggregateService.Get<EstateAggregate>(Arg<Guid>.Any(), Arg<CancellationToken>.Any())
            .ThrowsAsync(new Exception("Test exception"));

        var result = await this.DomainService.RemoveContractFromMerchant(TestData.Commands.RemoveMerchantContractCommand, TestContext.Current.CancellationToken);
        result.IsSuccess().ShouldBeFalse();
    }
}

