using EventStore.Client;
using KurrentDB.Client;
using TransactionProcessing.Shared.Serialisation;
using TransactionProcessing.UnionResults;
using TestHosts.Clients;
using TestHosts.DataTransferObjects.AgencyBanking;
using TransactionProcessor.DataTransferObjects.Requests.Contract;
using TransactionProcessor.DataTransferObjects.Requests.Estate;
using TransactionProcessor.DataTransferObjects.Requests.Merchant;
using TransactionProcessor.DataTransferObjects.Requests.MerchantSchedule;
using TransactionProcessor.DataTransferObjects.Requests.Operator;
using TransactionProcessor.DataTransferObjects.Responses.Contract;
using TransactionProcessor.DataTransferObjects.Responses.Estate;
using TransactionProcessor.DataTransferObjects.Responses.Operator;
using TransactionProcessor.DataTransferObjects.Responses.Settlement;
using AssignOperatorRequest = TransactionProcessor.DataTransferObjects.Requests.Estate.AssignOperatorRequest;

namespace TransactionProcessor.IntegrationTesting.Helpers;

using System.Net;
using System.Text;
using System.Text.Json;
using Client;
using DataTransferObjects;
using TransactionProcessing.Shared.IntegrationTesting;
using Shouldly;
using TransactionProcessor.DataTransferObjects.Requests.Transaction;
using TransactionProcessor.DataTransferObjects.Requests.Voucher;
using TransactionProcessor.DataTransferObjects.Responses.Merchant;
using TransactionProcessor.DataTransferObjects.Responses.Transaction;
using TransactionProcessor.DataTransferObjects.Responses.Voucher;

public class TransactionProcessorSteps
{
    private readonly ITransactionProcessorClient TransactionProcessorClient;

    private readonly HttpClient TestHostHttpClient;
    private readonly KurrentDBProjectionManagementClient ProjectionManagementClient;
    private readonly IAgencyBankingClient AgencyBankingClient;

    public TransactionProcessorSteps(ITransactionProcessorClient transactionProcessorClient,
                                     HttpClient testHostHttpClient, KurrentDBProjectionManagementClient projectionManagementClient,
                                     IAgencyBankingClient agencyBankingClient)
    {
        this.TransactionProcessorClient = transactionProcessorClient;
        this.TestHostHttpClient = testHostHttpClient;
        this.ProjectionManagementClient = projectionManagementClient;
        this.AgencyBankingClient = agencyBankingClient;
    }

    public async Task<Guid> WhenIGetTheEstateSettlementReportForEstateForMerchantWithTheStartDateAndTheEndDateTheFollowingDataIsReturned(String accessToken, DateTime stateDate, DateTime endDate, ReqnrollExtensions.SettlementDetails expectedSettlementDetails)
    {
        DataTransferObjects.Responses.Settlement.SettlementResponse? matchingSettlement = null;

        await Retry.For(async () => {
                Result<List<DataTransferObjects.Responses.Settlement.SettlementResponse>> settlementList =
                    await this.TransactionProcessorClient.GetSettlements(accessToken,
                        expectedSettlementDetails.EstateId,
                        expectedSettlementDetails.MerchantId,
                        stateDate.ToString("yyyyMMdd"),
                        endDate.ToString("yyyyMMdd"),
                        CancellationToken.None);

                settlementList.IsSuccess().ShouldBeTrue(settlementList.GetErrorMessage());
                settlementList.Data.ShouldNotBeNull();
                settlementList.Data.ShouldNotBeEmpty();
                if (expectedSettlementDetails.MerchantId != Guid.Empty)
                {
                    settlementList.Data.Count.ShouldBe(1, $"Expected the merchant filter [{expectedSettlementDetails.MerchantId}] to return exactly one settlement.");
                }

                matchingSettlement =
                    settlementList.Data.SingleOrDefault(s => s.SettlementDate == expectedSettlementDetails.SettlementDate &&
                                                             s.NumberOfFeesSettled == expectedSettlementDetails.NumberOfFeesSettled &&
                                                             s.ValueOfFeesSettled == expectedSettlementDetails.ValueOfFeesSettled && s.IsCompleted == expectedSettlementDetails.IsCompleted);
                matchingSettlement.ShouldNotBeNull($"Expected a completed settlement for merchant [{expectedSettlementDetails.MerchantId}] on [{expectedSettlementDetails.SettlementDate:yyyy-MM-dd}] with [{expectedSettlementDetails.NumberOfFeesSettled}] fees totaling [{expectedSettlementDetails.ValueOfFeesSettled}].");
            },
            TimeSpan.FromMinutes(2));

        return matchingSettlement!.SettlementId;
    }

    public async Task WhenIGetTheEstateSettlementReportForEstateForMerchantWithTheDateTheFollowingFeesAreSettled(String accessToken, List<ReqnrollExtensions.SettlementFeeDetails> settlementFeeDetailsList)
    {
        var settlements = settlementFeeDetailsList.DistinctBy(d => new {
            d.EstateId,
            d.MerchantId,
            d.SettlementId
        }).Select(s => new {
            s.EstateId,
            s.MerchantId,
            s.SettlementId
        });

        foreach (var settlementFeeDetails in settlements)
        {
            await Retry.For(async () => {
                Result<DataTransferObjects.Responses.Settlement.SettlementResponse> settlement =
                    await this.TransactionProcessorClient.GetSettlement(accessToken,
                                                          settlementFeeDetails.EstateId,
                                                          settlementFeeDetails.MerchantId,
                                                          settlementFeeDetails.SettlementId,
                                                          CancellationToken.None);

                settlement.IsSuccess().ShouldBeTrue(settlement.GetErrorMessage());

                settlement.Data.SettlementFees.ShouldNotBeNull();
                settlement.Data.SettlementFees.ShouldNotBeEmpty();

                List<ReqnrollExtensions.SettlementFeeDetails> settlementFees = settlementFeeDetailsList.Where(s => s.EstateId == settlementFeeDetails.EstateId &&
                                                                                                                   s.MerchantId == settlementFeeDetails.MerchantId &&
                                                                                                                   s.SettlementId == settlementFeeDetails.SettlementId).ToList();

                foreach (ReqnrollExtensions.SettlementFeeDetails feeDetails in settlementFees)
                {
                    SettlementFeeResponse settlementFee =
                        settlement.Data.SettlementFees.SingleOrDefault(sf => sf.FeeDescription == feeDetails.FeeDescription && sf.IsSettled == feeDetails.IsSettled &&
                                                                             sf.OperatorIdentifier == feeDetails.Operator &&
                                                                             sf.CalculatedValue == feeDetails.CalculatedValue);

                    settlementFee.ShouldNotBeNull();
                }
            },
                            TimeSpan.FromMinutes(3));
        }
    }

    public async Task WhenIGetTheMerchantsForThenMerchantsWillBeReturned(String accessToken, String estateName, List<EstateDetails> estateDetailsList, Int32 expectedMerchantCount)
    {
        Guid estateId = Guid.NewGuid();
        EstateDetails estateDetails = estateDetailsList.SingleOrDefault(e => e.EstateName == estateName);
        estateDetails.ShouldNotBeNull();

        String token = accessToken;
        if (estateDetails != null)
        {
            estateId = estateDetails.EstateId;
            if (String.IsNullOrEmpty(estateDetails.AccessToken) == false)
            {
                token = estateDetails.AccessToken;
            }
        }

        await Retry.For(async () => {
            Result<List<MerchantResponse>> getMerchantsResult = await this.TransactionProcessorClient
                .GetMerchants(token, estateDetails.EstateId, CancellationToken.None)
                .ConfigureAwait(false);
            getMerchantsResult.IsSuccess().ShouldBeTrue(getMerchantsResult.GetErrorMessage());
            List<MerchantResponse> merchantList = getMerchantsResult.Data;
            merchantList.ShouldNotBeNull();
            merchantList.ShouldNotBeEmpty();
            merchantList.Count.ShouldBe(expectedMerchantCount);
        });
    }
    public async Task WhenIGetTheMerchantForEstateAnErrorIsReturned(String accessToken, String estateName, String merchantName, List<EstateDetails> estateDetailsList)
    {
        Guid estateId = Guid.NewGuid();
        EstateDetails estateDetails = estateDetailsList.SingleOrDefault(e => e.EstateName == estateName);
        estateDetails.ShouldNotBeNull();

        String token = accessToken;
        if (estateDetails != null)
        {
            estateId = estateDetails.EstateId;
            if (String.IsNullOrEmpty(estateDetails.AccessToken) == false)
            {
                token = estateDetails.AccessToken;
            }
        }

        Guid merchantId = Guid.NewGuid();

        Result<MerchantResponse> result = await this.TransactionProcessorClient
            .GetMerchant(token, estateDetails.EstateId, merchantId, CancellationToken.None)
            .ConfigureAwait(false);
        result.IsSuccess().ShouldBeFalse();
        result.GetErrors().Any(error => error.ErrorType == ErrorType.NotFound).ShouldBeTrue();
    }

    public async Task WhenIPerformTheFollowingTransactions(String accessToken, List<(EstateDetails, Guid, String, TransactionRequest)> serialisedMessages)
    {
        foreach ((EstateDetails, Guid, String, TransactionRequest) serialisedMessage in serialisedMessages) {
            if (serialisedMessage.Item4 is LogonTransactionRequest ltr) {
                Result<LogonTransactionResponse> logonResult = await this.TransactionProcessorClient.PerformTransaction(accessToken, ltr, CancellationToken.None);
                logonResult.IsSuccess().ShouldBeTrue(logonResult.GetErrorMessage());
                serialisedMessage.Item1.AddTransactionResponse(serialisedMessage.Item2, serialisedMessage.Item3, logonResult.Data);
            }
            if (serialisedMessage.Item4 is SaleTransactionRequest str) {
                Result<SaleTransactionResponse> saleResult = await this.TransactionProcessorClient.PerformTransaction(accessToken, str, CancellationToken.None);
                saleResult.IsSuccess().ShouldBeTrue(saleResult.GetErrorMessage());
                serialisedMessage.Item1.AddTransactionResponse(serialisedMessage.Item2, serialisedMessage.Item3, saleResult.Data);
            }
            if (serialisedMessage.Item4 is ReconciliationRequest rr) {
                Result<ReconciliationResponse> reconciliationResult = await this.TransactionProcessorClient.PerformTransaction(accessToken, rr, CancellationToken.None);
                reconciliationResult.IsSuccess().ShouldBeTrue(reconciliationResult.GetErrorMessage());
                serialisedMessage.Item1.AddTransactionResponse(serialisedMessage.Item2, serialisedMessage.Item3, reconciliationResult.Data);
            }
        }
    }

    public async Task WhenISetTheMerchantsSettlementSchedule(String accessToken, List<(EstateDetails, Guid, SetSettlementScheduleRequest)> requests)
    {
        foreach ((EstateDetails, Guid, SetSettlementScheduleRequest) request in requests)
        {
            Result result = await this.TransactionProcessorClient.SetMerchantSettlementSchedule(accessToken,
                request.Item1.EstateId,
                request.Item2,
                request.Item3,
                CancellationToken.None);
            result.IsSuccess().ShouldBeTrue(result.GetErrorMessage());

            await Retry.For(async () =>
            {
                Result<MerchantResponse> merchantResult = await this.TransactionProcessorClient.GetMerchant(
                    accessToken,
                    request.Item1.EstateId,
                    request.Item2,
                    CancellationToken.None);
                merchantResult.IsSuccess().ShouldBeTrue(merchantResult.GetErrorMessage());
                MerchantResponse? merchant = merchantResult.Data;
                merchant.ShouldNotBeNull();
                merchant.SettlementSchedule.ShouldBe(request.Item3.SettlementSchedule);
            });
        }
    }

    public async Task WhenICreateTheFollowingMerchantSchedules(String accessToken,
                                                               List<(EstateDetails estate, Guid merchantId, CreateMerchantScheduleRequest request)> requests)
    {
        foreach ((EstateDetails estate, Guid merchantId, CreateMerchantScheduleRequest request) scheduleRequest in requests)
        {
            Result result = await this.TransactionProcessorClient.CreateMerchantSchedule(accessToken,
                scheduleRequest.estate.EstateId,
                scheduleRequest.merchantId,
                scheduleRequest.request,
                CancellationToken.None);

            result.IsSuccess().ShouldBeTrue(result.GetErrorMessage());

            await Retry.For(async () => {
                Result<MerchantScheduleResponse> getMerchantScheduleResult = await this.TransactionProcessorClient.GetMerchantScheduleFromReadModel(accessToken,
                    scheduleRequest.estate.EstateId,
                    scheduleRequest.merchantId,
                    scheduleRequest.request.Year,
                    CancellationToken.None);

                getMerchantScheduleResult.IsSuccess().ShouldBeTrue(getMerchantScheduleResult.GetErrorMessage());
                MerchantScheduleResponse merchantSchedule = getMerchantScheduleResult.Data;
                merchantSchedule.ShouldNotBeNull();

                merchantSchedule.Year.ShouldBe(scheduleRequest.request.Year);
                merchantSchedule.Months.Count.ShouldBe(scheduleRequest.request.Months.Count);

                foreach (MerchantScheduleMonthRequest expectedMonth in scheduleRequest.request.Months.OrderBy(m => m.Month))
                {
                    MerchantScheduleMonthResponse actualMonth = merchantSchedule.Months.Single(m => m.Month == expectedMonth.Month);
                    actualMonth.ClosedDays.OrderBy(day => day).ToList().ShouldBe(expectedMonth.ClosedDays.OrderBy(day => day).ToList());
                }
            });
        }
    }

    public async Task WhenISwapTheMerchantDeviceTheDeviceIsSwapped(String accessToken, List<(EstateDetails, Guid, String, SwapMerchantDeviceRequest)> requests)
    {
        foreach ((EstateDetails, Guid, String, SwapMerchantDeviceRequest) request in requests)
        {
            Result swapResult = await this.TransactionProcessorClient
                .SwapDeviceForMerchant(accessToken,
                    request.Item1.EstateId,
                    request.Item2,
                    request.Item3,
                    request.Item4,
                    CancellationToken.None).ConfigureAwait(false);
            swapResult.IsSuccess().ShouldBeTrue(swapResult.GetErrorMessage());

            //this.TestingContext.Logger.LogInformation($"Device {newDeviceIdentifier} assigned to Merchant {merchantName}");

            await Retry.For(async () => {
                Result<MerchantResponse> getMerchantResult = await this.TransactionProcessorClient
                    .GetMerchant(accessToken, request.Item1.EstateId, request.Item2, CancellationToken.None)
                    .ConfigureAwait(false);
                getMerchantResult.IsSuccess().ShouldBeTrue(getMerchantResult.GetErrorMessage());
                MerchantResponse? merchantResponse = getMerchantResult.Data;
                merchantResponse.ShouldNotBeNull();
                merchantResponse.Devices.ContainsValue(request.Item4.NewDeviceIdentifier).ShouldBeTrue();
            });
        }
    }

    public async Task WhenIMakeTheFollowingMerchantDepositsTheDepositIsRejected(String accessToken, List<(EstateDetails, Guid, MakeMerchantDepositRequest)> makeDepositRequests)
    {
        foreach ((EstateDetails, Guid, MakeMerchantDepositRequest) makeDepositRequest in makeDepositRequests)
        {

            Result result = await this.TransactionProcessorClient.MakeMerchantDeposit(accessToken, makeDepositRequest.Item1.EstateId,
                makeDepositRequest.Item2, makeDepositRequest.Item3, CancellationToken.None).ConfigureAwait(false);

            result.IsSuccess().ShouldBeFalse();
        }
    }

    public async Task WhenIMakeTheFollowingAutomaticMerchantDeposits(List<String> makeDepositRequests)
    {
        foreach (String makeDepositRequest in makeDepositRequests)
        {
            HttpRequestMessage requestMessage = new HttpRequestMessage(HttpMethod.Post, "/api/testbank");
            requestMessage.Content = new StringContent(makeDepositRequest, Encoding.UTF8, "application/json");
            HttpResponseMessage responseMessage = await this.TestHostHttpClient.SendAsync(requestMessage);

            responseMessage.IsSuccessStatusCode.ShouldBeTrue();
        }
    }

    public async Task WhenIMakeTheFollowingMerchantWithdrawals(String accessToken, List<(EstateDetails, Guid, MakeMerchantWithdrawalRequest)> requests)
    {
        foreach ((EstateDetails, Guid, MakeMerchantWithdrawalRequest) makeMerchantWithdrawalRequest in requests)
        {
            Result<MerchantBalanceResponse> balanceBeforeResult = await this.TransactionProcessorClient.GetMerchantBalance(
                accessToken,
                makeMerchantWithdrawalRequest.Item1.EstateId,
                makeMerchantWithdrawalRequest.Item2,
                CancellationToken.None);
            balanceBeforeResult.IsSuccess().ShouldBeTrue(balanceBeforeResult.GetErrorMessage());
            MerchantBalanceResponse? balanceBefore = balanceBeforeResult.Data;
            balanceBefore.ShouldNotBeNull();

            Result result = await this.TransactionProcessorClient
                .MakeMerchantWithdrawal(accessToken,
                    makeMerchantWithdrawalRequest.Item1.EstateId,
                    makeMerchantWithdrawalRequest.Item2,
                    makeMerchantWithdrawalRequest.Item3,
                    CancellationToken.None).ConfigureAwait(false);

            result.IsSuccess().ShouldBeTrue(result.GetErrorMessage());

            await Retry.For(async () =>
            {
                Result<MerchantBalanceResponse> balanceAfterResult = await this.TransactionProcessorClient.GetMerchantBalance(
                    accessToken,
                    makeMerchantWithdrawalRequest.Item1.EstateId,
                    makeMerchantWithdrawalRequest.Item2,
                    CancellationToken.None);
                balanceAfterResult.IsSuccess().ShouldBeTrue(balanceAfterResult.GetErrorMessage());
                MerchantBalanceResponse? balanceAfter = balanceAfterResult.Data;
                balanceAfter.ShouldNotBeNull();
                balanceAfter.Balance.ShouldBe(balanceBefore.Balance - makeMerchantWithdrawalRequest.Item3.Amount);
            });
        }
    }

    public async Task<Dictionary<Guid, MerchantResponse>> WhenICreateTheFollowingMerchants(string accessToken, List<(EstateDetails estate, CreateMerchantRequest request, Boolean enableAgencyBanking)> requests)
    {
        Dictionary<Guid, MerchantResponse> createdMerchants = new();

        List<(Guid, Guid, String)> merchants = new();

        foreach ((EstateDetails estate, CreateMerchantRequest request, Boolean enableAgencyBanking) request in requests)
        {

            Result<Guid> result = await this.TransactionProcessorClient
                .CreateMerchant(accessToken, request.estate.EstateId, request.request, CancellationToken.None)
                .ConfigureAwait(false);

            result.IsSuccess().ShouldBeTrue(result.GetErrorMessage());

            if (request.enableAgencyBanking) {
                CreateAgentRequest createAgentRequest = new() {
                    AgentId = result.Data.ToString(),
                    DailyLimit = 100000,
                    Name = request.request.Name,
                    MinimumFloat = 10000,
                    Email = request.request.Contact.EmailAddress,
                    Location = request.request.Address.AddressLine1,
                    PhoneNumber = request.request.Contact.PhoneNumber
                };
                Result enableAgencyBankingResult = await this.AgencyBankingClient.CreateRetailAgent(createAgentRequest, CancellationToken.None);
                enableAgencyBankingResult.IsSuccess().ShouldBeTrue(enableAgencyBankingResult.GetErrorMessage());

                await Retry.For(async () =>
                {
                    Result<AgentResponse> agentResult = await this.AgencyBankingClient.GetAgentById(createAgentRequest.AgentId, CancellationToken.None);
                    agentResult.IsSuccess().ShouldBeTrue(agentResult.GetErrorMessage());
                    AgentResponse? agent = agentResult.Data;
                    agent.ShouldNotBeNull();
                    agent.AgentId.ShouldBe(createAgentRequest.AgentId);
                    agent.Name.ShouldBe(createAgentRequest.Name);
                });

                // Activate the agent
                ActivateAgentRequest activateAgentRequest = new ActivateAgentRequest { ActivatedBy = "INTEGRATIONTEST" };
                Result activateAgentResult = await this.AgencyBankingClient.ActivateAgent(createAgentRequest.AgentId, activateAgentRequest, CancellationToken.None);
                activateAgentResult.IsSuccess().ShouldBeTrue(activateAgentResult.GetErrorMessage());

                await Retry.For(async () =>
                {
                    Result<AgentResponse> agentResult = await this.AgencyBankingClient.GetAgentById(createAgentRequest.AgentId, CancellationToken.None);
                    agentResult.IsSuccess().ShouldBeTrue(agentResult.GetErrorMessage());
                    AgentResponse? agent = agentResult.Data;
                    agent.ShouldNotBeNull();
                    agent.Active.ShouldBeTrue();
                    agent.ActivatedBy.ShouldBe(activateAgentRequest.ActivatedBy);
                });

                ConfigureFloatRequest configureFloatRequest = new ConfigureFloatRequest {
                    AgentId = createAgentRequest.AgentId, DailyFloatLimit = 100000, MaximumFloat = 100000, MinimumFloat = 10000,
                };
                Result configureFloatResult = await this.AgencyBankingClient.ConfigureFloat(configureFloatRequest, CancellationToken.None);
                configureFloatResult.IsSuccess().ShouldBeTrue(configureFloatResult.GetErrorMessage());

                await Retry.For(async () =>
                {
                    Result<FloatConfigurationResponse> floatConfigurationResult = await this.AgencyBankingClient.GetFloatConfigurationByAgentId(
                        createAgentRequest.AgentId,
                        CancellationToken.None);
                    floatConfigurationResult.IsSuccess().ShouldBeTrue(floatConfigurationResult.GetErrorMessage());
                    FloatConfigurationResponse? floatConfiguration = floatConfigurationResult.Data;
                    floatConfiguration.ShouldNotBeNull();
                    floatConfiguration.AgentId.ShouldBe(createAgentRequest.AgentId);
                    floatConfiguration.DailyFloatLimit.ShouldBe(configureFloatRequest.DailyFloatLimit);
                    floatConfiguration.MaximumFloat.ShouldBe(configureFloatRequest.MaximumFloat);
                    floatConfiguration.MinimumFloat.ShouldBe(configureFloatRequest.MinimumFloat);
                });

                FloatCreditRequest floatCreditRequest = new FloatCreditRequest() {
                    AgentId = createAgentRequest.AgentId,
                    Amount = 10000,
                    Narration = "Test Credit",
                    SourceAccount = "Test Account",
                    TransactionId = Guid.NewGuid().ToString()
                };
                Result floatCreditResult = await this.AgencyBankingClient.CreditFloat(floatCreditRequest, CancellationToken.None);
                floatCreditResult.IsSuccess().ShouldBeTrue(floatCreditResult.GetErrorMessage());

                await Retry.For(async () =>
                {
                    Result<FloatHistoryResponse[]> floatHistoryResult = await this.AgencyBankingClient.GetLastFloatEntries(
                        createAgentRequest.AgentId,
                        1,
                        CancellationToken.None);
                    floatHistoryResult.IsSuccess().ShouldBeTrue(floatHistoryResult.GetErrorMessage());
                    FloatHistoryResponse[]? floatHistory = floatHistoryResult.Data;
                    floatHistory.ShouldNotBeNull();
                    floatHistory.ShouldNotBeEmpty();
                    FloatHistoryResponse latestFloatEntry = floatHistory.Single();
                    latestFloatEntry.AgentId.ShouldBe(createAgentRequest.AgentId);
                    latestFloatEntry.TransactionId.ShouldBe(floatCreditRequest.TransactionId);
                    latestFloatEntry.Amount.ShouldBe(floatCreditRequest.Amount);
                });
            }


            merchants.Add((request.estate.EstateId, result.Data, request.request.Name));
        }

        foreach ((Guid, Guid, String) m in merchants)
        {
            MerchantResponse merchant = null;
            await Retry.For(async () => {
                Result<MerchantResponse> getMerchantResult = await this.TransactionProcessorClient
                    .GetMerchant(accessToken, m.Item1, m.Item2, CancellationToken.None)
                    .ConfigureAwait(false);
                getMerchantResult.IsSuccess().ShouldBeTrue(getMerchantResult.GetErrorMessage());
                merchant = getMerchantResult.Data;
                merchant.ShouldNotBeNull();

                string projectionName = "MerchantBalanceProjection";
                String partitionId = $"MerchantBalance-{m.Item2:N}";

                Result<MerchantBalanceResponse> getMerchantBalanceResult = await this.TransactionProcessorClient.GetMerchantBalance(accessToken, m.Item1, m.Item2, CancellationToken.None);
                getMerchantBalanceResult.IsSuccess().ShouldBeTrue(getMerchantBalanceResult.GetErrorMessage());
                getMerchantBalanceResult.Data.ShouldNotBeNull();

                // Force a read model database hit
                Result<MerchantBalanceResponse> getMerchantBalanceResult2 = await this.TransactionProcessorClient.GetMerchantBalance(accessToken, m.Item1, m.Item2, CancellationToken.None, liveBalance: false);
                getMerchantBalanceResult2.IsSuccess().ShouldBeTrue(getMerchantBalanceResult2.GetErrorMessage());
                getMerchantBalanceResult2.Data.ShouldNotBeNull();
            });
            merchant.ShouldNotBeNull();
            createdMerchants.Add(m.Item2, merchant);
        }

        return createdMerchants;
    }

    public void ValidateTransactions(List<(TransactionResponse, String, String, String)> transactions)
    {
        foreach ((TransactionResponse, String, String, String) transaction in transactions)
        {
            this.ValidateTransactionResponse((dynamic)transaction.Item1, transaction.Item2, transaction.Item3, transaction.Item4);
        }
    }

    private void ValidateTransactionResponse(LogonTransactionResponse logonTransactionResponse, String transactionNumber, String expectedResponseCode, String expectedResponseMessage)
    {

        logonTransactionResponse.ResponseCode.ShouldBe(expectedResponseCode, $"Transaction Number {transactionNumber} verification failed");
        this.ValidateResponseMessage(logonTransactionResponse.ResponseMessage, transactionNumber, expectedResponseMessage);
    }

    private void ValidateTransactionResponse(SaleTransactionResponse saleTransactionResponse, String transactionNumber, String expectedResponseCode, String expectedResponseMessage)
    {
        saleTransactionResponse.ResponseCode.ShouldBe(expectedResponseCode, $"Transaction Number {transactionNumber} verification failed");
        this.ValidateResponseMessage(saleTransactionResponse.ResponseMessage, transactionNumber, expectedResponseMessage);
    }

    private void ValidateTransactionResponse(ReconciliationResponse reconciliationResponse, String transactionNumber, String expectedResponseCode, String expectedResponseMessage)
    {
        reconciliationResponse.ResponseCode.ShouldBe(expectedResponseCode, $"Transaction Number {transactionNumber} verification failed");
        this.ValidateResponseMessage(reconciliationResponse.ResponseMessage, transactionNumber, expectedResponseMessage);
    }

    private void ValidateResponseMessage(String actualResponseMessage, String transactionNumber, String expectedResponseMessage)
    {
        if (String.IsNullOrWhiteSpace(expectedResponseMessage) || expectedResponseMessage == "*")
        {
            return;
        }

        actualResponseMessage.ShouldBe(expectedResponseMessage, $"Transaction Number {transactionNumber} verification failed");
    }

    public async Task WhenIRequestTheReceiptIsResent(String accessToken, List<TransactionResponse> transactions)
    {
        foreach (TransactionResponse transactionResponse in transactions) {
            SaleTransactionResponse saleTransactionResponse = transactionResponse as SaleTransactionResponse;
            await Retry.For(async () => {
                                Result result = await this.TransactionProcessorClient.ResendEmailReceipt(accessToken,
                                                                                                          transactionResponse.EstateId,
                                                                                                          transactionResponse.TransactionId,
                                                                                                          CancellationToken.None);
                                result.IsSuccess().ShouldBeTrue(result.GetErrorMessage());
                            });

        }
    }

    public async Task ThenTheFollowingEntriesAppearInTheMerchantsBalanceHistoryForEstateAndMerchant(String accessToken, DateTime startDate, DateTime endDate, List<ReqnrollExtensions.BalanceEntry> balanceEntries)
    {

        var merchants = balanceEntries.GroupBy(b => new { b.EstateId, b.MerchantId }).Select(b => new {
                                                                                                          b.Key.EstateId,
                                                                                                          b.Key.MerchantId,
                                                                                                          NumberEntries = b.Count()
                                                                                                      });


        foreach (var m in merchants)
        {
            List<MerchantBalanceChangedEntryResponse> balanceHistory = null;
            List<ReqnrollExtensions.BalanceEntry> merchantEntries = balanceEntries.Where(b => b.EstateId == m.EstateId && b.MerchantId == m.MerchantId).ToList();

            await Retry.For(async () => {
                    Result<List<MerchantBalanceChangedEntryResponse>> balanceHistoryResult =
                                    await this.TransactionProcessorClient.GetMerchantBalanceHistory(accessToken,
                                                                                                    m.EstateId,
                                                                                                    m.MerchantId,
                                                                                                    startDate,
                                                                                                    endDate,
                                                                                                    CancellationToken.None);

                    balanceHistoryResult.IsSuccess().ShouldBeTrue(balanceHistoryResult.GetErrorMessage());
                    balanceHistory = balanceHistoryResult.Data;
                                balanceHistory.ShouldNotBeNull();
                                balanceHistory.ShouldNotBeEmpty();
                                balanceHistory.Count.ShouldBe(m.NumberEntries);
                                foreach (ReqnrollExtensions.BalanceEntry merchantEntry in merchantEntries)
                                {


                                    MerchantBalanceChangedEntryResponse balanceEntry =
                                        balanceHistory.SingleOrDefault(m => m.Reference == merchantEntry.Reference &&
                                                                            m.DateTime.Date == merchantEntry.DateTime &&
                                                                            m.DebitOrCredit == merchantEntry.EntryType &&
                                                                            m.ChangeAmount == merchantEntry.ChangeAmount);

                                    balanceEntry.ShouldNotBeNull($"EntryDateTime [{merchantEntry.DateTime.ToString("yyyy-MM-dd")}] Ref [{merchantEntry.Reference}] DebitOrCredit [{merchantEntry.EntryType}] ChangeAmount [{merchantEntry.ChangeAmount}]");
                                }

                },
                TimeSpan.FromMinutes(10),
                TimeSpan.FromSeconds(30));
        }
    }

    public async Task SendRequestToTestHost<T>(List<T> objects, String url){
        foreach (T o in objects){
            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, url);

            httpRequestMessage.Content = new StringContent(StringSerialiser.Serialise(o), Encoding.UTF8, "application/json");

            HttpResponseMessage response = await this.TestHostHttpClient.SendAsync(httpRequestMessage);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    public async Task GivenTheFollowingBillsAreAvailableAtThePataPawaPostPaidHost(List<ReqnrollExtensions.PataPawaBill> bills){
        await this.SendRequestToTestHost<ReqnrollExtensions.PataPawaBill>(bills, "/api/developer/patapawapostpay/createbill");
    }

    public async Task GivenTheFollowingMetersAreAvailableAtThePataPawaPrePaidHost(List<ReqnrollExtensions.PataPawaMeter> meters){
        await this.SendRequestToTestHost<ReqnrollExtensions.PataPawaMeter>(meters, "/api/developer/patapawaprepay/createmeter");
    }

    public async Task GivenTheFollowingUsersAreAvailableAtThePataPawaPrePaidHost(List<ReqnrollExtensions.PataPawaUser> users){
        await this.SendRequestToTestHost<ReqnrollExtensions.PataPawaUser>(users, "/api/developer/patapawaprepay/createuser");
    }

    public async Task<GetVoucherResponse> GetVoucherByTransactionNumber(String accessToken, EstateDetails estate, SaleTransactionResponse transactionResponse)
    {
        GetVoucherResponse voucher = null;
        await Retry.For(async () => {
                            Result<GetVoucherResponse> getVoucherResult = await this.TransactionProcessorClient.GetVoucherByTransactionId(accessToken,
                                                                                                      estate.EstateId,
                                                                                                      transactionResponse.TransactionId,
                                                                                                      CancellationToken.None);
                            getVoucherResult.IsSuccess().ShouldBeTrue(getVoucherResult.GetErrorMessage());
                            voucher = getVoucherResult.Data;
                            voucher.ShouldNotBeNull();
                        });
        return voucher;
    }

    public async Task RedeemVoucher(String accessToken, EstateDetails estate, GetVoucherResponse voucher, Decimal expectedBalance)
    {
        RedeemVoucherRequest redeemVoucherRequest = new RedeemVoucherRequest
                                                    {
                                                        EstateId = estate.EstateId,
                                                        RedeemedDateTime = DateTime.Now,
                                                        VoucherCode = voucher.VoucherCode
                                                    };
        // Do the redeem
        await Retry.For(async () =>
                        {
                            Result<RedeemVoucherResponse> redeemVoucherResult = await this.TransactionProcessorClient
                                                                       .RedeemVoucher(accessToken, redeemVoucherRequest, CancellationToken.None)
                                                                       .ConfigureAwait(false);
                            redeemVoucherResult.IsSuccess().ShouldBeTrue(redeemVoucherResult.GetErrorMessage());
                            //RedeemVoucherResponse response = redeemVoucherResult.Data;
                            //response.ShouldNotBeNull();
                            //response.RemainingBalance.ShouldBe(expectedBalance);

                            var x = await this.TransactionProcessorClient.GetVoucherByCode(accessToken, estate.EstateId, voucher.VoucherCode, CancellationToken.None);
                            x.IsSuccess().ShouldBeTrue(x.GetErrorMessage());
                            x.Data.Balance.ShouldBe(expectedBalance);
                        });
    }

    public async Task WhenIProcessTheSettlementForOnEstateThenFeesAreMarkedAsSettledAndTheSettlementIsCompleted(String accessToken, ReqnrollExtensions.ProcessSettlementRequest request, Int32 expectedNumberFeesSettled)
    {
        // Processing an already-completed settlement is a no-op, so retrying the command is
        // safe when the first request fails before the HTTP client can determine its outcome.
        await Retry.For(async () =>
                        {
                            var result = await this.TransactionProcessorClient.ProcessSettlement(accessToken,
                                request.SettlementDate,
                                request.EstateDetails.EstateId,
                                request.MerchantId,
                                CancellationToken.None);

                            result.IsSuccess().ShouldBeTrue(
                                $"Failed to process settlement for estate '{request.EstateDetails.EstateId}', " +
                                $"merchant '{request.MerchantId}', date '{request.SettlementDate:yyyy-MM-dd}'. " +
                                result.GetErrorMessage());
                        },
                        TimeSpan.FromMinutes(2),
                        TimeSpan.FromSeconds(5));

        await Retry.For(async () => {
                            Result<SettlementResponse> getSettlementByDateResult =
                                await this.TransactionProcessorClient.GetSettlementByDate(accessToken,
                                                                                          request.SettlementDate,
                                                                                          request.EstateDetails.EstateId,
                                                                                          request.MerchantId,
                                                                                          CancellationToken.None);
                            getSettlementByDateResult.IsSuccess().ShouldBeTrue(getSettlementByDateResult.GetErrorMessage());
                            SettlementResponse? settlement = getSettlementByDateResult.Data;
                            settlement.ShouldNotBeNull();

                            settlement.NumberOfFeesPendingSettlement.ShouldBe(0);
                            settlement.NumberOfFeesSettled.ShouldBe(expectedNumberFeesSettled);
                            settlement.SettlementCompleted.ShouldBeTrue();
                        },
                        TimeSpan.FromMinutes(2));
    }

    public async Task WhenIGetTheCompletedSettlementsTheFollowingInformationShouldBeReturned(String accessToken, List<(EstateDetails, Guid, DateTime, Int32)> requests)
    {
        foreach ((EstateDetails, Guid, DateTime, Int32) request in requests)
        {
            await Retry.For(async () => {
                Result<SettlementResponse> getSettlementByDateResult =
                    await this.TransactionProcessorClient.GetSettlementByDate(accessToken,
                                                                                              request.Item3,
                                                                                              request.Item1.EstateId,
                                                                                              request.Item2,
                                                                                              CancellationToken.None);
                            getSettlementByDateResult.IsSuccess().ShouldBeTrue(getSettlementByDateResult.GetErrorMessage());
                            SettlementResponse? settlement = getSettlementByDateResult.Data;
                            settlement.ShouldNotBeNull();
                                settlement.NumberOfFeesSettled.ShouldBe(request.Item4, $"Settlement date {request.Item3}");
                            },
                            TimeSpan.FromMinutes(3));
        }
    }

    public async Task WhenIGetThePendingSettlementsTheFollowingInformationShouldBeReturned(String accessToken, List<(EstateDetails, Guid, DateTime, Int32)> requests)
    {
        foreach ((EstateDetails, Guid, DateTime, Int32) request in requests)
        {
            await Retry.For(async () => {
                                Result<SettlementResponse> getSettlementByDateResult =
                                    await this.TransactionProcessorClient.GetSettlementByDate(accessToken,
                                                                                              request.Item3,
                                                                                              request.Item1.EstateId,
                                                                                              request.Item2,
                                                                                              CancellationToken.None);

                                getSettlementByDateResult.IsSuccess().ShouldBeTrue(getSettlementByDateResult.GetErrorMessage());
                                SettlementResponse settlement = getSettlementByDateResult.Data;
                                settlement.ShouldNotBeNull();
                                settlement.NumberOfFeesPendingSettlement.ShouldBe(request.Item4, $"Settlement date {request.Item3}");
                            },
                            TimeSpan.FromMinutes(3));
        }
    }

    public async Task<List<EstateResponse>> WhenICreateTheFollowingEstatesX(String accessToken, List<CreateEstateRequest> requests) {
        Dictionary<Guid, CreateEstateRequest> createdEstates = new();

        foreach (CreateEstateRequest createEstateRequest in requests)
        {
            Result<Guid> result = await this.TransactionProcessorClient
                                            .CreateEstate(accessToken, createEstateRequest, CancellationToken.None)
                                            .ConfigureAwait(false);

            result.IsSuccess().ShouldBeTrue(result.GetErrorMessage());
            createdEstates.Add(result.Data, createEstateRequest);
        }

        List<EstateResponse> results = new List<EstateResponse>();
        foreach (KeyValuePair<Guid, CreateEstateRequest> createEstateRequest in createdEstates)
        {
            EstateResponse estate = null;
            await Retry.For(async () => {
                    Result<List<EstateResponse>> getEstatesResult = await this.TransactionProcessorClient
                        .GetEstates(accessToken, createEstateRequest.Key, CancellationToken.None).ConfigureAwait(false);

                    List<EstateResponse>? estates = null;
                    try
                    {
                        if (getEstatesResult.IsSuccess() == false)
                        {
                            String errors = String.Join(" | ", getEstatesResult.GetErrors().Select(error => $"{error.ErrorType}: {error.Message}"));
                            throw new InvalidOperationException($"GetEstates failed for estate {createEstateRequest.Key}: {errors}");
                        }

                        estates = getEstatesResult.Data;
                        estates.ShouldNotBeNull();
                        estates.Count.ShouldBe(1);
                        estate = estates.Single();
                        estate.EstateName.ShouldBe(createEstateRequest.Value.EstateName);
                        estate.EstateReference.ShouldNotBeNullOrWhiteSpace();
                    }
                    catch
                    {
                        StringBuilder snapshot = new StringBuilder();
                        snapshot.Append($"estateId={createEstateRequest.Key}, expectedName={createEstateRequest.Value.EstateName}, ");
                        snapshot.Append($"isSuccess={getEstatesResult.IsSuccess()}, ");
                        snapshot.Append($"rows={(estates == null ? "null" : estates.Count.ToString())}");

                        if (estates != null)
                        {
                            for (Int32 i = 0; i < estates.Count; i++)
                            {
                                EstateResponse currentEstate = estates[i];
                                snapshot.Append($", row[{i}]={{id={currentEstate.EstateId}, name={currentEstate.EstateName}, reference={currentEstate.EstateReference ?? "<null>"}}}");
                            }
                        }

                        Console.WriteLine($"[CreateEstate retry] {snapshot}");
                        throw;
                    }
                },
                retryFor: TimeSpan.FromSeconds(180)).ConfigureAwait(false);

            results.Add(estate);
        }

        return results;
    }

    public async Task<List<MerchantResponse>> WhenIUpdateTheFollowingMerchants(string accessToken, List<(EstateDetails estate, Guid merchantId, UpdateMerchantRequest request)> requests)
    {
        List<MerchantResponse> responses = new List<MerchantResponse>();

        foreach ((EstateDetails estate, Guid merchantId, UpdateMerchantRequest request) request in requests)
        {
            Result updateResult = await this.TransactionProcessorClient
                .UpdateMerchant(accessToken, request.estate.EstateId, request.merchantId, request.request, CancellationToken.None)
                .ConfigureAwait(false);
            updateResult.IsSuccess().ShouldBeTrue(updateResult.GetErrorMessage());
        }

        foreach ((EstateDetails estate, Guid merchantId, UpdateMerchantRequest request) request in requests)
        {
            MerchantResponse merchant = null;
            await Retry.For(async () => {
                Result<MerchantResponse> getMerchantResult = await this.TransactionProcessorClient
                    .GetMerchant(accessToken, request.estate.EstateId, request.merchantId, CancellationToken.None)
                    .ConfigureAwait(false);
                getMerchantResult.IsSuccess().ShouldBeTrue(getMerchantResult.GetErrorMessage());
                merchant = getMerchantResult.Data;
                merchant.ShouldNotBeNull();
                merchant.MerchantName.ShouldBe(request.request.Name);
                merchant.SettlementSchedule.ShouldBe(request.request.SettlementSchedule);
            });
            merchant.ShouldNotBeNull();
            responses.Add(merchant);
        }

        return responses;
    }

    public async Task<List<MerchantResponse>> WhenISetTheOpeningHoursOfTheFollowingMerchants(string accessToken, List<(EstateDetails estate, Guid merchantId, MerchantOpeningRequest request)> requests)
    {
        List<MerchantResponse> responses = new List<MerchantResponse>();

        foreach ((EstateDetails estate, Guid merchantId, MerchantOpeningRequest request) request in requests)
        {
            Result updateResult = await this.TransactionProcessorClient
                .UpdateMerchantOpeningHours(accessToken, request.estate.EstateId, request.merchantId, request.request, CancellationToken.None)
                .ConfigureAwait(false);
            updateResult.IsSuccess().ShouldBeTrue(updateResult.GetErrorMessage());
        }

        foreach ((EstateDetails estate, Guid merchantId, MerchantOpeningRequest request) request in requests)
        {
            MerchantResponse merchant = null;
            await Retry.For(async () => {
                Result<MerchantResponse> getMerchantResult = await this.TransactionProcessorClient
                    .GetMerchant(accessToken, request.estate.EstateId, request.merchantId, CancellationToken.None)
                    .ConfigureAwait(false);
                getMerchantResult.IsSuccess().ShouldBeTrue(getMerchantResult.GetErrorMessage());
                merchant = getMerchantResult.Data;
                merchant.ShouldNotBeNull();
                merchant.OpeningHours.ShouldNotBeNull();
                merchant.OpeningHours[DayOfWeek.Sunday].Opening.ShouldBe(request.request.Sunday.Opening);
                merchant.OpeningHours[DayOfWeek.Sunday].Closing.ShouldBe(request.request.Sunday.Closing);
                merchant.OpeningHours[DayOfWeek.Monday].Opening.ShouldBe(request.request.Monday.Opening);
                merchant.OpeningHours[DayOfWeek.Monday].Closing.ShouldBe(request.request.Monday.Closing);
                merchant.OpeningHours[DayOfWeek.Tuesday].Opening.ShouldBe(request.request.Tuesday.Opening);
                merchant.OpeningHours[DayOfWeek.Tuesday].Closing.ShouldBe(request.request.Tuesday.Closing);
                merchant.OpeningHours[DayOfWeek.Wednesday].Opening.ShouldBe(request.request.Wednesday.Opening);
                merchant.OpeningHours[DayOfWeek.Wednesday].Closing.ShouldBe(request.request.Wednesday.Closing);
                merchant.OpeningHours[DayOfWeek.Thursday].Opening.ShouldBe(request.request.Thursday.Opening);
                merchant.OpeningHours[DayOfWeek.Thursday].Closing.ShouldBe(request.request.Thursday.Closing);
                merchant.OpeningHours[DayOfWeek.Friday].Opening.ShouldBe(request.request.Friday.Opening);
                merchant.OpeningHours[DayOfWeek.Friday].Closing.ShouldBe(request.request.Friday.Closing);
                merchant.OpeningHours[DayOfWeek.Saturday].Opening.ShouldBe(request.request.Saturday.Opening);
                merchant.OpeningHours[DayOfWeek.Saturday].Closing.ShouldBe(request.request.Saturday.Closing);
                merchant.OpeningHours[DayOfWeek.Sunday].Opening.ShouldBe(request.request.Sunday.Opening);
                merchant.OpeningHours[DayOfWeek.Sunday].Closing.ShouldBe(request.request.Sunday.Closing);
            });
            merchant.ShouldNotBeNull();
            responses.Add(merchant);
        }

        return responses;
    }

    public async Task<List<(EstateDetails, MerchantOperatorResponse)>> WhenIAssignTheFollowingOperatorToTheMerchants(string accessToken, List<(EstateDetails estate, Guid merchantId, DataTransferObjects.Requests.Merchant.AssignOperatorRequest request)> requests)
    {

        List<(EstateDetails, MerchantOperatorResponse)> result = new();

        List<(EstateDetails estate, Guid merchantId, Guid operatorId)> merchantOperators = new();
        foreach ((EstateDetails estate, Guid merchantId, DataTransferObjects.Requests.Merchant.AssignOperatorRequest request) request in requests)
        {
            var assignOperatorToMerchantResult = await this.TransactionProcessorClient.AssignOperatorToMerchant(accessToken,
                    request.estate.EstateId,
                    request.merchantId,
                    request.request,
                    CancellationToken.None).ConfigureAwait(false);
            assignOperatorToMerchantResult.IsSuccess().ShouldBeTrue(assignOperatorToMerchantResult.GetErrorMessage());
            merchantOperators.Add((request.estate, request.merchantId, request.request.OperatorId));
        }

        foreach ((EstateDetails estate, Guid merchantId, Guid operatorId) m in merchantOperators)
        {
            MerchantOperatorResponse op = null;
            await Retry.For(async () => {
                Result<MerchantResponse> getMerchantResult = await this.TransactionProcessorClient
                    .GetMerchant(accessToken, m.estate.EstateId, m.merchantId, CancellationToken.None)
                    .ConfigureAwait(false);
                getMerchantResult.IsSuccess().ShouldBeTrue(getMerchantResult.GetErrorMessage());
                MerchantResponse? merchant = getMerchantResult.Data;
                merchant.ShouldNotBeNull();
                merchant.Operators.ShouldNotBeNull();
                op = merchant.Operators.SingleOrDefault(o => o.OperatorId == m.operatorId);
                op.ShouldNotBeNull();
            });
            op.ShouldNotBeNull();
            result.Add((m.estate, op));
        }

        return result;
    }

    public async Task<List<(Guid, EstateOperatorResponse)>> WhenICreateTheFollowingOperators(String accessToken, List<(EstateDetails estate, CreateOperatorRequest request)> requests)
    {
        List<(Guid, EstateOperatorResponse)> results = new List<(Guid, EstateOperatorResponse)>();
        foreach ((EstateDetails estate, CreateOperatorRequest request) request in requests)
        {
            Result<Guid> result = await this.TransactionProcessorClient
                                            .CreateOperator(accessToken,
                                                request.estate.EstateId,
                                                request.request,
                                                CancellationToken.None).ConfigureAwait(false);

            result.IsSuccess().ShouldBeTrue(result.GetErrorMessage());
        }

        foreach ((EstateDetails estate, CreateOperatorRequest request) request in requests)
        {
            OperatorResponse @operator = null;
            await Retry.For(async () => {
                Result<List<OperatorResponse>> operators = await this.TransactionProcessorClient
                    .GetOperators(accessToken, request.estate.EstateId, CancellationToken.None).ConfigureAwait(false);
                operators.IsSuccess().ShouldBeTrue(operators.GetErrorMessage());
                operators.Data.ShouldNotBeNull();
                @operator = operators.Data.SingleOrDefault(o => o.Name == request.request.Name);
                @operator.ShouldNotBeNull();
            });
            @operator.ShouldNotBeNull();
            request.estate.AddOperator(@operator.OperatorId, request.request.Name);
            results.Add((request.estate.EstateId,
                new EstateOperatorResponse
                {
                    OperatorId = @operator.OperatorId,
                    Name = request.request.Name,
                    RequireCustomMerchantNumber = request.request.RequireCustomMerchantNumber.GetValueOrDefault(),
                    RequireCustomTerminalNumber = request.request.RequireCustomTerminalNumber.GetValueOrDefault()
                }));
        }

        return results;
    }

    public async Task GivenIHaveAssignedTheFollowingOperatorsToTheEstates(String accessToken, List<(EstateDetails estate, DataTransferObjects.Requests.Estate.AssignOperatorRequest request)> requests)
    {
        List<(Guid, EstateOperatorResponse)> results = new List<(Guid, EstateOperatorResponse)>();
        foreach ((EstateDetails estate, DataTransferObjects.Requests.Estate.AssignOperatorRequest request) request in requests)
        {
            Result result = await this.TransactionProcessorClient.AssignOperatorToEstate(accessToken,
                request.estate.EstateId,
                request.request,
                CancellationToken.None);
            result.IsSuccess().ShouldBeTrue(result.GetErrorMessage());
        }

        // verify at the read model
        foreach ((EstateDetails estate, AssignOperatorRequest request) request in requests)
        {
            EstateOperatorResponse operatorResponse = null;
            await Retry.For(async () => {
                    Result<EstateResponse> getEstateResult = await this.TransactionProcessorClient.GetEstate(accessToken,
                        request.estate.EstateId,
                        CancellationToken.None);
                    getEstateResult.IsSuccess().ShouldBeTrue(getEstateResult.GetErrorMessage());
                    EstateResponse? e = getEstateResult.Data;
                    e.ShouldNotBeNull();
                    e.Operators.ShouldNotBeNull();
                    operatorResponse = e.Operators.SingleOrDefault(o => o.OperatorId == request.request.OperatorId);
                    operatorResponse.ShouldNotBeNull();
                },
                retryFor: TimeSpan.FromSeconds(180)).ConfigureAwait(false);
            operatorResponse.ShouldNotBeNull();
            results.Add((request.estate.EstateId, operatorResponse));
            request.estate.AddAssignedOperator(operatorResponse.OperatorId);
        }
    }

    public async Task<List<ContractResponse>> GivenICreateAContractWithTheFollowingValues(string accessToken, List<(EstateDetails, CreateContractRequest)> requests)
    {
        List<ContractResponse> contractList = new List<ContractResponse>();

        foreach ((EstateDetails, CreateContractRequest) request in requests)
        {
            Result<Guid> result = await this.TransactionProcessorClient.CreateContract(accessToken, request.Item1.EstateId, request.Item2,
                CancellationToken.None);
            result.IsSuccess().ShouldBeTrue(result.GetErrorMessage());
        }

        foreach ((EstateDetails, CreateContractRequest) request in requests)
        {
            ContractResponse contract = null;
            await Retry.For(async () => {
                Result<List<ContractResponse>> getContractsResult = await this.TransactionProcessorClient.GetContracts(accessToken, request.Item1.EstateId, CancellationToken.None).ConfigureAwait(false);
                getContractsResult.IsSuccess().ShouldBeTrue(getContractsResult.GetErrorMessage());
                getContractsResult.Data.ShouldNotBeNull();
                contract = getContractsResult.Data.Single(c => c.Description == request.Item2.Description);
            });
            contract.ShouldNotBeNull();
            contractList.Add(contract);
        }

        return contractList;
    }

    public async Task WhenICreateTheFollowingProducts(String accessToken, List<(EstateDetails, Contract, AddProductToContractRequest)> requests)
    {
        List<(EstateDetails, Contract, AddProductToContractRequest)> estateContractProducts = new();
        foreach ((EstateDetails, Contract, AddProductToContractRequest) request in requests)
        {
            Result result = await this.TransactionProcessorClient.AddProductToContract(accessToken,
                request.Item1.EstateId,
                request.Item2.ContractId,
                request.Item3,
                CancellationToken.None);
            result.IsSuccess().ShouldBeTrue(result.GetErrorMessage());
            estateContractProducts.Add((request.Item1, request.Item2, request.Item3));
        }

        foreach ((EstateDetails, Contract, AddProductToContractRequest) estateContractProduct in estateContractProducts)
        {

            await Retry.For(async () => {
                Result<ContractResponse> getContractResult = await this.TransactionProcessorClient.GetContract(accessToken, estateContractProduct.Item1.EstateId, estateContractProduct.Item2.ContractId, CancellationToken.None).ConfigureAwait(false);
                getContractResult.IsSuccess().ShouldBeTrue(getContractResult.GetErrorMessage());
                ContractResponse contract = getContractResult.Data;
                contract.ShouldNotBeNull();

                ContractProduct product = contract.Products.SingleOrDefault(c => c.Name == estateContractProduct.Item3.ProductName);
                product.ShouldNotBeNull();

                estateContractProduct.Item2.AddProduct(product.ProductId,
                    estateContractProduct.Item3.ProductName,
                    estateContractProduct.Item3.DisplayText,
                    estateContractProduct.Item3.Value);
            });
        }
    }

    public async Task WhenIAddTheFollowingTransactionFees(String accessToken, List<(EstateDetails, Contract, Product, AddTransactionFeeForProductToContractRequest)> requests)
    {
        List<(EstateDetails, Contract, Product, AddTransactionFeeForProductToContractRequest)> estateContractProductsFees = new();
        foreach ((EstateDetails, Contract, Product, AddTransactionFeeForProductToContractRequest) request in requests)
        {
            Result result = await this.TransactionProcessorClient.AddTransactionFeeForProductToContract(accessToken,
                                                                          request.Item1.EstateId,
                                                                          request.Item2.ContractId,
                                                                          request.Item3.ProductId,
                                                                          request.Item4,
                                                                          CancellationToken.None);
            result.IsSuccess().ShouldBeTrue(result.GetErrorMessage());
            estateContractProductsFees.Add(request);
        }

        foreach ((EstateDetails, Contract, Product, AddTransactionFeeForProductToContractRequest) estateContractProductsFee in estateContractProductsFees)
        {
            await Retry.For(async () => {
                Result<ContractResponse> getContractResult = await this.TransactionProcessorClient.GetContract(accessToken, estateContractProductsFee.Item1.EstateId, estateContractProductsFee.Item2.ContractId, CancellationToken.None).ConfigureAwait(false);
                getContractResult.IsSuccess().ShouldBeTrue(getContractResult.GetErrorMessage());
                ContractResponse contract = getContractResult.Data;
                contract.ShouldNotBeNull();

                ContractProduct product = contract.Products.SingleOrDefault(c => c.ProductId == estateContractProductsFee.Item3.ProductId);
                product.ShouldNotBeNull();

                ContractProductTransactionFee? transactionFee = TransactionFeeMatcher.Find(product.TransactionFees, estateContractProductsFee.Item4);
                transactionFee.ShouldNotBeNull();

                estateContractProductsFee.Item3.AddTransactionFee(transactionFee.TransactionFeeId,
                                                                  estateContractProductsFee.Item4.CalculationType,
                                                                  estateContractProductsFee.Item4.FeeType,
                                                                  estateContractProductsFee.Item4.Description,
                                                                  estateContractProductsFee.Item4.Value);

                foreach (MerchantResponse merchant in estateContractProductsFee.Item1.GetMerchants())
                {
                    Result<List<ContractProductTransactionFee>> feesResult = await this.TransactionProcessorClient.GetTransactionFeesForProduct(accessToken,
                                                                                                                     estateContractProductsFee.Item1.EstateId,
                                                                                                                     merchant.MerchantId,
                                                                                                                     contract.ContractId,
                                                                                                                     product.ProductId,
                                                                                                                     CancellationToken.None);
                    feesResult.IsSuccess().ShouldBeTrue(feesResult.GetErrorMessage());
                    List<ContractProductTransactionFee>? fees = feesResult.Data;
                    fees.ShouldNotBeNull();

                    ContractProductTransactionFee? fee = fees.SingleOrDefault(f => f.TransactionFeeId == transactionFee.TransactionFeeId);
                    fee.ShouldNotBeNull();
                }
            });
        }
    }

    public async Task<List<(EstateDetails, MerchantResponse, String)>> GivenIHaveAssignedTheFollowingDevicesToTheMerchants(string accessToken, List<(EstateDetails, Guid, AddMerchantDeviceRequest)> requests)
    {
        List<(EstateDetails, MerchantResponse, String)> result = new();
        List<(EstateDetails estate, Guid merchantId, String deviceIdentifier)> merchantDevices = new();
        foreach ((EstateDetails, Guid, AddMerchantDeviceRequest) request in requests)
        {
            Result addDeviceResult = await this.TransactionProcessorClient
                .AddDeviceToMerchant(accessToken,
                                     request.Item1.EstateId,
                                     request.Item2,
                                     request.Item3,
                                     CancellationToken.None)
                .ConfigureAwait(false);
            addDeviceResult.IsSuccess().ShouldBeTrue(addDeviceResult.GetErrorMessage());
            merchantDevices.Add((request.Item1, request.Item2, request.Item3.DeviceIdentifier));
        }

        foreach ((EstateDetails estate, Guid merchantId, String deviceIdentifier) m in merchantDevices)
        {
            MerchantResponse merchant = null;
            String verifiedDeviceIdentifier = null;
            await Retry.For(async () => {
                Result<MerchantResponse> getMerchantResult = await this.TransactionProcessorClient
                    .GetMerchant(accessToken, m.estate.EstateId, m.merchantId, CancellationToken.None)
                    .ConfigureAwait(false);
                getMerchantResult.IsSuccess().ShouldBeTrue(getMerchantResult.GetErrorMessage());
                merchant = getMerchantResult.Data;
                merchant.ShouldNotBeNull();
                KeyValuePair <Guid, String> device = merchant.Devices.SingleOrDefault(o => o.Value == m.deviceIdentifier);
                device.Value.ShouldNotBeNull();
                verifiedDeviceIdentifier = device.Value;
            });
            merchant.ShouldNotBeNull();
            verifiedDeviceIdentifier.ShouldNotBeNull();
            result.Add((m.estate, merchant, verifiedDeviceIdentifier));
        }

        return result;
    }

    public async Task WhenIAddTheFollowingContractsToTheFollowingMerchants(String accessToken, List<(EstateDetails, Guid, Guid)> requests)
    {
        foreach ((EstateDetails, Guid, Guid) request in requests)
        {
            AddMerchantContractRequest addMerchantContractRequest = new AddMerchantContractRequest
            {
                ContractId = request.Item3
            };
            Result result = await this.TransactionProcessorClient.AddContractToMerchant(accessToken,
                request.Item1.EstateId,
                request.Item2,
                addMerchantContractRequest,
                CancellationToken.None);
            result.IsSuccess().ShouldBeTrue(result.GetErrorMessage());

            await Retry.For(async () =>
            {
                Result<List<ContractResponse>> merchantContractsResult = await this.TransactionProcessorClient
                    .GetMerchantContracts(accessToken, request.Item1.EstateId, request.Item2, CancellationToken.None)
                    .ConfigureAwait(false);
                merchantContractsResult.IsSuccess().ShouldBeTrue(
                    $"Unable to read contracts for estate '{request.Item1.EstateId}' and merchant '{request.Item2}' " +
                    $"after adding contract '{request.Item3}'. {merchantContractsResult.GetErrorMessage()}");

                merchantContractsResult.Data.ShouldNotBeNull(
                    $"The merchant-contract read model returned no data for estate '{request.Item1.EstateId}' " +
                    $"and merchant '{request.Item2}' after adding contract '{request.Item3}'.");

                ContractResponse? contract = merchantContractsResult.Data
                    .SingleOrDefault(c => c.ContractId == request.Item3);
                contract.ShouldNotBeNull(
                    $"Contract '{request.Item3}' was not present in the merchant-contract read model for " +
                    $"estate '{request.Item1.EstateId}' and merchant '{request.Item2}'.");
            });
        }
    }

    public async Task GivenIMakeTheFollowingManualMerchantDeposits(String accessToken, (EstateDetails, Guid, MakeMerchantDepositRequest) request)
    {
        Result<MerchantBalanceResponse> balanceBeforeResult = await this.TransactionProcessorClient.GetMerchantBalance(
            accessToken,
            request.Item1.EstateId,
            request.Item2,
            CancellationToken.None);
        balanceBeforeResult.IsSuccess().ShouldBeTrue(balanceBeforeResult.GetErrorMessage());
        MerchantBalanceResponse? balanceBefore = balanceBeforeResult.Data;
        balanceBefore.ShouldNotBeNull();

        Result result = await this.TransactionProcessorClient.MakeMerchantDeposit(accessToken, request.Item1.EstateId, request.Item2, request.Item3, CancellationToken.None).ConfigureAwait(false);
        result.IsSuccess().ShouldBeTrue(result.GetErrorMessage());

        await Retry.For(async () =>
        {
            Result<MerchantBalanceResponse> balanceAfterResult = await this.TransactionProcessorClient.GetMerchantBalance(
                accessToken,
                request.Item1.EstateId,
                request.Item2,
                CancellationToken.None);
            balanceAfterResult.IsSuccess().ShouldBeTrue(balanceAfterResult.GetErrorMessage());
            MerchantBalanceResponse? balanceAfter = balanceAfterResult.Data;
            balanceAfter.ShouldNotBeNull();
            balanceAfter.Balance.ShouldBe(balanceBefore.Balance + request.Item3.Amount);
        });
    }

    public async Task WhenICreateTheFollowingSecurityUsers(String accessToken, List<CreateNewUserRequest> requests, List<EstateDetails> estateDetailsList)
    {
        foreach (CreateNewUserRequest createNewUserRequest in requests)
        {
            EstateDetails? estateDetails = estateDetailsList.SingleOrDefault(e => e.EstateId == createNewUserRequest.EstateId.GetValueOrDefault());
            estateDetails.ShouldNotBeNull();


            if (createNewUserRequest.UserType == 1)
            {
                CreateEstateUserRequest request = new CreateEstateUserRequest
                {
                    EmailAddress = createNewUserRequest.EmailAddress,
                    FamilyName = createNewUserRequest.FamilyName,
                    GivenName = createNewUserRequest.GivenName,
                    MiddleName = createNewUserRequest.MiddleName,
                    Password = createNewUserRequest.Password
                };
                Result estateResult = await this.TransactionProcessorClient.CreateEstateUser(accessToken,
                                                         estateDetails.EstateId,
                                                         request,
                                                         CancellationToken.None);
                estateResult.IsSuccess().ShouldBeTrue(estateResult.GetErrorMessage());
                estateDetails.SetEstateUser(request.EmailAddress, request.Password);
            }
            else
            {
                // Creating a merchant user
                String token = accessToken;
                if (String.IsNullOrEmpty(estateDetails.AccessToken) == false)
                {
                    token = estateDetails.AccessToken;
                }

                CreateMerchantUserRequest createMerchantUserRequest = new CreateMerchantUserRequest
                {
                    EmailAddress = createNewUserRequest.EmailAddress,
                    FamilyName = createNewUserRequest.FamilyName,
                    GivenName = createNewUserRequest.GivenName,
                    MiddleName = createNewUserRequest.MiddleName,
                    Password = createNewUserRequest.Password
                };

                Result merchantResult = await this.TransactionProcessorClient.CreateMerchantUser(token,
                                                           estateDetails.EstateId,
                                                           createNewUserRequest.MerchantId.Value,
                                                           createMerchantUserRequest,
                                                           CancellationToken.None);
                merchantResult.IsSuccess().ShouldBeTrue(merchantResult.GetErrorMessage());

                estateDetails.AddMerchantUser(createNewUserRequest.MerchantName, createMerchantUserRequest.EmailAddress, createMerchantUserRequest.Password);
            }
        }
    }

    public async Task WhenIGetTheEstateTheEstateDetailsAreReturnedAsFollows(String accessToken, String estateName, List<EstateDetails> estateDetailsList, List<String> expectedEstateDetails)
    {
        expectedEstateDetails.ShouldHaveSingleItem();
        Guid estateId = Guid.NewGuid();
        EstateDetails estateDetails = estateDetailsList.SingleOrDefault(e => e.EstateName == estateName);
        estateDetails.ShouldNotBeNull();

        String token = accessToken;
        if (estateDetails != null)
        {
            estateId = estateDetails.EstateId;
            if (String.IsNullOrEmpty(estateDetails.AccessToken) == false)
            {
                token = estateDetails.AccessToken;
            }
        }

        await Retry.For(async () => {
            Result<EstateResponse> getEstateResult = await this.TransactionProcessorClient.GetEstate(token, estateId, CancellationToken.None).ConfigureAwait(false);
            getEstateResult.IsSuccess().ShouldBeTrue(getEstateResult.GetErrorMessage());
            EstateResponse? estate = getEstateResult.Data;
            estate.ShouldNotBeNull();
            estate.EstateName.ShouldBe(expectedEstateDetails.Single());
        });
    }

    public async Task WhenIGetAllTheOperatorsTheFollowingDetailsAreReturned(String accessToken, List<(EstateDetails, Guid, OperatorResponse)> expectedOperatorResponses)
    {
        expectedOperatorResponses.ShouldNotBeEmpty();
        IEnumerable<Guid> distinctEstates = expectedOperatorResponses.Select(e => e.Item1).DistinctBy(e => e.EstateId).Select(e => e.EstateId);

        foreach (Guid estateId in distinctEstates)
        {
            await Retry.For(async () => {
                Result<List<OperatorResponse>> getOperatorsResult = await this.TransactionProcessorClient.GetOperators(accessToken, estateId, CancellationToken.None);
                getOperatorsResult.IsSuccess().ShouldBeTrue(getOperatorsResult.GetErrorMessage());
                List<OperatorResponse>? operatorList = getOperatorsResult.Data;
                operatorList.ShouldNotBeNull();

                List<OperatorResponse> expectedOperators = expectedOperatorResponses
                    .Where(e => e.Item1.EstateId == estateId)
                    .Select(e => e.Item3)
                    .ToList();
                operatorList.Count.ShouldBe(expectedOperators.Count);

                foreach (OperatorResponse expectedOperator in expectedOperators)
                {
                    OperatorResponse? operatorResponse = operatorList.SingleOrDefault(o => o.OperatorId == expectedOperator.OperatorId);
                    operatorResponse.ShouldNotBeNull();
                    operatorResponse.RequireCustomMerchantNumber.ShouldBe(expectedOperator.RequireCustomMerchantNumber);
                    operatorResponse.RequireCustomTerminalNumber.ShouldBe(expectedOperator.RequireCustomTerminalNumber);
                    operatorResponse.Name.ShouldBe(expectedOperator.Name);
                }
            });
        }
    }
    public async Task WhenIGetTheEstateTheEstateOperatorDetailsAreReturnedAsFollows(String accessToken, String estateName, List<EstateDetails> estateDetailsList, List<String> expectedOperators)
    {
        expectedOperators.ShouldNotBeEmpty();
        Guid estateId = Guid.NewGuid();
        EstateDetails estateDetails = estateDetailsList.SingleOrDefault(e => e.EstateName == estateName);
        estateDetails.ShouldNotBeNull();

        String token = accessToken;
        if (estateDetails != null)
        {
            estateId = estateDetails.EstateId;
            if (String.IsNullOrEmpty(estateDetails.AccessToken) == false)
            {
                token = estateDetails.AccessToken;
            }
        }

        await Retry.For(async () => {
            Result<List<EstateResponse>> getEstatesResult = await this.TransactionProcessorClient.GetEstates(token, estateId, CancellationToken.None).ConfigureAwait(false);
            getEstatesResult.IsSuccess().ShouldBeTrue(getEstatesResult.GetErrorMessage());
            getEstatesResult.Data.ShouldNotBeEmpty();
            EstateResponse estate = getEstatesResult.Data.Single();
            estate.Operators.ShouldNotBeNull();
            foreach (String expectedOperator in expectedOperators)
            {
                EstateOperatorResponse? op = estate.Operators.SingleOrDefault(o => o.Name == expectedOperator);
                op.ShouldNotBeNull();
            }
        });
    }

    public async Task WhenIGetTheEstateTheEstateSecurityUserDetailsAreReturnedAsFollows(String accessToken, String estateName, List<EstateDetails> estateDetailsList, List<String> expectedSecurityUsers)
    {
        expectedSecurityUsers.ShouldNotBeEmpty();
        Guid estateId = Guid.NewGuid();
        EstateDetails estateDetails = estateDetailsList.SingleOrDefault(e => e.EstateName == estateName);
        estateDetails.ShouldNotBeNull();

        String token = accessToken;
        if (estateDetails != null)
        {
            estateId = estateDetails.EstateId;
            if (String.IsNullOrEmpty(estateDetails.AccessToken) == false)
            {
                token = estateDetails.AccessToken;
            }
        }

        await Retry.For(async () => {
            Result<EstateResponse> getEstateResult = await this.TransactionProcessorClient.GetEstate(token, estateId, CancellationToken.None).ConfigureAwait(false);
            getEstateResult.IsSuccess().ShouldBeTrue(getEstateResult.GetErrorMessage());
            EstateResponse? estate = getEstateResult.Data;
            estate.ShouldNotBeNull();
            estate.SecurityUsers.ShouldNotBeNull();
            foreach (String expectedSecurityUser in expectedSecurityUsers)
            {
                SecurityUserResponse? user = estate.SecurityUsers.SingleOrDefault(o => o.EmailAddress == expectedSecurityUser);
                user.ShouldNotBeNull();
            }
        });
    }

    public async Task WhenIGetTheEstateAnErrorIsReturned(String accessToken, String estateName, List<EstateDetails> estateDetailsList, String errorStatus)
    {
        Guid estateId = Guid.NewGuid();
        Result<EstateResponse> result = await this.TransactionProcessorClient.GetEstate(accessToken, estateId, CancellationToken.None).ConfigureAwait(false);
        result.IsSuccess().ShouldBeFalse(result.GetErrorMessage());
        ErrorType errorType = Enum.Parse<ErrorType>(errorStatus);
        result.GetErrors().Any(error => error.ErrorType == errorType).ShouldBeTrue();
    }

    public async Task WhenIRemoveTheOperatorFromEstateTheOperatorIsRemoved(String accessToken, List<EstateDetails> estateDetailsList, String estateName, String operatorName)
    {
        EstateDetails estateDetails = estateDetailsList.SingleOrDefault(e => e.EstateName == estateName);
        estateDetails.ShouldNotBeNull();
        Guid operatorId = estateDetails.GetOperatorId(operatorName);

        Result removeResult = await this.TransactionProcessorClient
            .RemoveOperatorFromEstate(accessToken, estateDetails.EstateId, operatorId, CancellationToken.None);
        removeResult.IsSuccess().ShouldBeTrue(removeResult.GetErrorMessage());

        await Retry.For(async () => {
            Result<EstateResponse> getEstateResult = await this.TransactionProcessorClient.GetEstate(accessToken, estateDetails.EstateId, CancellationToken.None);
            getEstateResult.IsSuccess().ShouldBeTrue(getEstateResult.GetErrorMessage());
            EstateResponse? estateResponse = getEstateResult.Data;
            estateResponse.ShouldNotBeNull();

            EstateOperatorResponse? operatorResponse = estateResponse.Operators.SingleOrDefault(c => c.OperatorId == operatorId);
            operatorResponse.ShouldNotBeNull();
            operatorResponse.IsDeleted.ShouldBeTrue();
        });
    }

    public async Task<List<OperatorResponse>> WhenIUpdateTheOperatorsWithTheFollowingDetails(string accessToken, List<(EstateDetails estate, Guid operatorId, UpdateOperatorRequest request)> requests)
    {
        List<OperatorResponse> responses = new List<OperatorResponse>();

        foreach ((EstateDetails estate, Guid operatorId, UpdateOperatorRequest request) request in requests)
        {
            Result updateResult = await this.TransactionProcessorClient
                .UpdateOperator(accessToken, request.estate.EstateId, request.operatorId, request.request, CancellationToken.None)
                .ConfigureAwait(false);
            updateResult.IsSuccess().ShouldBeTrue(updateResult.GetErrorMessage());
        }

        foreach ((EstateDetails estate, Guid operatorId, UpdateOperatorRequest request) request in requests)
        {
            OperatorResponse operatorResponse = null;
            await Retry.For(async () => {
                Result<OperatorResponse> getOperatorResult = await this.TransactionProcessorClient
                    .GetOperator(accessToken, request.estate.EstateId, request.operatorId, CancellationToken.None)
                    .ConfigureAwait(false);
                getOperatorResult.IsSuccess().ShouldBeTrue(getOperatorResult.GetErrorMessage());

                operatorResponse = getOperatorResult.Data;
                operatorResponse.ShouldNotBeNull();
                operatorResponse.Name.ShouldBe(request.request.Name);
                operatorResponse.RequireCustomTerminalNumber.ShouldBe(request.request.RequireCustomTerminalNumber.Value);
                operatorResponse.RequireCustomMerchantNumber.ShouldBe(request.request.RequireCustomMerchantNumber.Value);
            });
            operatorResponse.ShouldNotBeNull();
            responses.Add(operatorResponse);
            request.estate.UpdateOperator(request.operatorId, request.request.Name);
        }

        return responses;
    }

    public async Task ThenIGetTheContractsForTheFollowingContractDetailsAreReturned(String accessToken, String estateName, List<EstateDetails> estateDetailsList, List<(String, String)> contractDetails)
    {
        contractDetails.ShouldNotBeEmpty();

        Guid estateId = Guid.NewGuid();
        EstateDetails estateDetails = estateDetailsList.SingleOrDefault(e => e.EstateName == estateName);
        estateDetails.ShouldNotBeNull();

        String token = accessToken;
        if (estateDetails != null)
        {
            estateId = estateDetails.EstateId;
            if (String.IsNullOrEmpty(estateDetails.AccessToken) == false)
            {
                token = estateDetails.AccessToken;
            }
        }

        await Retry.For(async () => {
            Result<List<ContractResponse>> getContractsResult =
                await this.TransactionProcessorClient.GetContracts(token, estateDetails.EstateId, CancellationToken.None);
            getContractsResult.IsSuccess().ShouldBeTrue(getContractsResult.GetErrorMessage());
            List<ContractResponse>? contracts = getContractsResult.Data;
            contracts.ShouldNotBeNull();
            contracts.ShouldHaveSingleItem();
            ContractResponse contract = contracts.Single();
            contract.Products.ShouldNotBeNull();
            foreach ((String, String) contractDetail in contractDetails)
            {
                contract.Description.ShouldBe(contractDetail.Item1);
                contract.Products.Any(p => p.Name == contractDetail.Item2).ShouldBeTrue();
            }
            contract.Products.Count.ShouldBe(contractDetails.Select(c => c.Item2).Distinct().Count());
        });
    }

    public async Task ThenIGetTheMerchantContractsForForTheFollowingContractDetailsAreReturned(String accessToken, String estateName, String merchantName, List<EstateDetails> estateDetailsList, List<(String, String)> contractDetails)
    {
        contractDetails.ShouldNotBeEmpty();
        Guid estateId = Guid.NewGuid();
        EstateDetails estateDetails = estateDetailsList.SingleOrDefault(e => e.EstateName == estateName);
        estateDetails.ShouldNotBeNull();

        String token = accessToken;
        if (estateDetails != null)
        {
            estateId = estateDetails.EstateId;
            if (String.IsNullOrEmpty(estateDetails.AccessToken) == false)
            {
                token = estateDetails.AccessToken;
            }
        }

        Guid merchantId = estateDetails.GetMerchant(merchantName).MerchantId;

        await Retry.For(async () => {
            Result<List<ContractResponse>> getContractsResult =
                await this.TransactionProcessorClient.GetMerchantContracts(token, estateDetails.EstateId, merchantId, CancellationToken.None);
            getContractsResult.IsSuccess().ShouldBeTrue(getContractsResult.GetErrorMessage());

            List<ContractResponse> contracts = getContractsResult.Data;
            contracts.ShouldNotBeNull();
            contracts.ShouldHaveSingleItem();
            ContractResponse contractResponse = contracts.Single();
            contractResponse.Products.ShouldNotBeNull();

            foreach ((String, String) contract in contractDetails)
            {
                contractResponse.Description.ShouldBe(contract.Item1);
                contractResponse.Products.Any(p => p.Name == contract.Item2).ShouldBeTrue();
            }
            contractResponse.Products.Count.ShouldBe(contractDetails.Select(c => c.Item2).Distinct().Count());
        });
    }

    public async Task ThenIGetTheTransactionFeesForOnTheContractForTheFollowingFeesAreReturned(String accessToken, String estateName, String contractName, String productName, List<EstateDetails> estateDetailsList, List<(CalculationType, String, Decimal?, FeeType)> transactionFees)
    {
        transactionFees.ShouldNotBeEmpty();
        Guid estateId = Guid.NewGuid();
        EstateDetails estateDetails = estateDetailsList.SingleOrDefault(e => e.EstateName == estateName);
        estateDetails.ShouldNotBeNull();

        String token = accessToken;
        if (estateDetails != null)
        {
            estateId = estateDetails.EstateId;
            if (String.IsNullOrEmpty(estateDetails.AccessToken) == false)
            {
                token = estateDetails.AccessToken;
            }
        }

        Contract contract = estateDetails.GetContract(contractName);

        Product product = contract.GetProduct(productName);

        await Retry.For(async () => {
            Result<List<ContractProductTransactionFee>> transactionFeesResult =
                await this.TransactionProcessorClient.GetTransactionFeesForProduct(token,
                                                                     estateDetails.EstateId,
                                                                     Guid.Empty,
                                                                     contract.ContractId,
                                                                     product.ProductId,
                                                                     CancellationToken.None);

            transactionFeesResult.IsSuccess().ShouldBeTrue(transactionFeesResult.GetErrorMessage());
            List<ContractProductTransactionFee>? transactionFeesList = transactionFeesResult.Data;
            transactionFeesList.ShouldNotBeNull();
            transactionFeesList.Count.ShouldBe(transactionFees.Count);

            foreach ((CalculationType, String, Decimal?, FeeType) transactionFee in transactionFees)
            {
                Boolean feeFound = transactionFeesList.Any(f => f.CalculationType == transactionFee.Item1 && f.Description == transactionFee.Item2 &&
                                                                f.Value == transactionFee.Item3 && f.FeeType == transactionFee.Item4);

                feeFound.ShouldBeTrue();
            }
        });
    }

    public async Task WhenICreateAnotherContractWithTheSameValuesItShouldBeRejected(string accessToken, List<(EstateDetails, CreateContractRequest)> requests)
    {
        (EstateDetails, CreateContractRequest) createContractRequest = requests.Single();

        Result<Guid> result = await this.TransactionProcessorClient.CreateContract(accessToken, createContractRequest.Item1.EstateId,
            createContractRequest.Item2, CancellationToken.None);

        result.IsSuccess().ShouldBeFalse();
        result.GetErrors().Any(error => error.ErrorType == ErrorType.Conflict).ShouldBeTrue();

    }

    public async Task WhenIUpdateTheMerchantsAddressWithTheFollowingDetails(String accessToken, List<(EstateDetails, MerchantResponse, Guid, Address)> addressUpdatesList)
    {
        foreach ((EstateDetails, MerchantResponse, Guid, Address) addressUpdate in addressUpdatesList)
        {
            Result updateResult = await this.TransactionProcessorClient
                .UpdateMerchantAddress(accessToken,
                                       addressUpdate.Item1.EstateId,
                                       addressUpdate.Item2.MerchantId,
                                       addressUpdate.Item3,
                                       addressUpdate.Item4,
                                       CancellationToken.None);
            updateResult.IsSuccess().ShouldBeTrue(updateResult.GetErrorMessage());
        }

        foreach ((EstateDetails, MerchantResponse, Guid, Address) addressVerify in addressUpdatesList)
        {
            await Retry.For(async () => {
                Result<MerchantResponse> getMerchantResult = await this.TransactionProcessorClient.GetMerchant(accessToken, addressVerify.Item1.EstateId, addressVerify.Item2.MerchantId, CancellationToken.None);
                getMerchantResult.IsSuccess().ShouldBeTrue(getMerchantResult.GetErrorMessage());
                MerchantResponse? merchant = getMerchantResult.Data;
                merchant.ShouldNotBeNull();

                AddressResponse? address = merchant.Addresses.SingleOrDefault(a => a.AddressId == addressVerify.Item3);
                address.ShouldNotBeNull();
                address.AddressLine1.ShouldBe(addressVerify.Item4.AddressLine1);
                address.AddressLine2.ShouldBe(addressVerify.Item4.AddressLine2);
                address.AddressLine3.ShouldBe(addressVerify.Item4.AddressLine3);
                address.AddressLine4.ShouldBe(addressVerify.Item4.AddressLine4);
                address.Country.ShouldBe(addressVerify.Item4.Country);
                address.Region.ShouldBe(addressVerify.Item4.Region);
                address.Town.ShouldBe(addressVerify.Item4.Town);
                address.PostalCode.ShouldBe(addressVerify.Item4.PostalCode);
            });
        }
    }

    public async Task WhenIUpdateTheMerchantsContactWithTheFollowingDetails(String accessToken, List<(EstateDetails, MerchantResponse, Guid, Contact)> contactUpdatesList)
    {
        foreach ((EstateDetails, MerchantResponse, Guid, Contact) contactUpdate in contactUpdatesList)
        {
            Result updateResult = await this.TransactionProcessorClient
                .UpdateMerchantContact(accessToken,
                                       contactUpdate.Item1.EstateId,
                                       contactUpdate.Item2.MerchantId,
                                       contactUpdate.Item3,
                                       contactUpdate.Item4,
                                       CancellationToken.None);
            updateResult.IsSuccess().ShouldBeTrue(updateResult.GetErrorMessage());
        }

        foreach ((EstateDetails, MerchantResponse, Guid, Contact) contactVerify in contactUpdatesList)
        {
            await Retry.For(async () => {
                var getMerchantResult = await this.TransactionProcessorClient.GetMerchant(accessToken, contactVerify.Item1.EstateId, contactVerify.Item2.MerchantId, CancellationToken.None);
                getMerchantResult.IsSuccess().ShouldBeTrue(getMerchantResult.GetErrorMessage());
                MerchantResponse? merchant = getMerchantResult.Data;
                merchant.ShouldNotBeNull();

                ContactResponse? contact = merchant.Contacts.SingleOrDefault(c => c.ContactId == contactVerify.Item3);
                contact.ShouldNotBeNull();
                contact.ContactEmailAddress.ShouldBe(contactVerify.Item4.EmailAddress);
                contact.ContactPhoneNumber.ShouldBe(contactVerify.Item4.PhoneNumber);
                contact.ContactName.ShouldBe(contactVerify.Item4.ContactName);
            });
        }
    }

    public async Task WhenIRemoveTheContractFromMerchantOnTheContractIsRemoved(String accessToken, List<EstateDetails> estateDetailsList, String estateName, String merchantName, String contractName)
    {
        EstateDetails estateDetails = estateDetailsList.SingleOrDefault(e => e.EstateName == estateName);
        estateDetails.ShouldNotBeNull();
        Contract estateContract = estateDetails.GetContract(contractName);
        estateContract.ShouldNotBeNull();
        MerchantResponse merchant = estateDetails.GetMerchant(merchantName);

        //MerchantContractResponse? contract = merchant.Contracts.SingleOrDefault(c => c.ContractId == estateContract.ContractId);
        //contract.ShouldNotBeNull();

        Result removeResult = await this.TransactionProcessorClient
            .RemoveContractFromMerchant(accessToken,
                                        estateDetails.EstateId,
                                        merchant.MerchantId,
                                        estateContract.ContractId,
                                        CancellationToken.None);
        removeResult.IsSuccess().ShouldBeTrue(removeResult.GetErrorMessage());

        await Retry.For(async () => {
            Result<MerchantResponse> getMerchantResult = await this.TransactionProcessorClient.GetMerchant(accessToken, estateDetails.EstateId, merchant.MerchantId, CancellationToken.None);
            getMerchantResult.IsSuccess().ShouldBeTrue(getMerchantResult.GetErrorMessage());
            MerchantResponse? merchantResponse = getMerchantResult.Data;
            merchantResponse.ShouldNotBeNull();

            MerchantContractResponse? contractResponse = merchantResponse.Contracts.SingleOrDefault(c => c.ContractId == estateContract.ContractId);
            contractResponse.ShouldNotBeNull();
            contractResponse.IsDeleted.ShouldBeTrue();
        });
    }

    public async Task WhenIRemoveTheOperatorFromMerchantOnTheOperatorIsRemoved(String accessToken, List<EstateDetails> estateDetailsList, String estateName, String merchantName, String operatorName)
    {
        EstateDetails estateDetails = estateDetailsList.SingleOrDefault(e => e.EstateName == estateName);
        estateDetails.ShouldNotBeNull();
        Guid operatorId = estateDetails.GetOperatorId(operatorName);
        MerchantResponse merchant = estateDetails.GetMerchant(merchantName);

        Result removeResult = await this.TransactionProcessorClient
            .RemoveOperatorFromMerchant(accessToken,
                                        estateDetails.EstateId,
                                        merchant.MerchantId,
                                        operatorId,
                                        CancellationToken.None);
        removeResult.IsSuccess().ShouldBeTrue(removeResult.GetErrorMessage());

        await Retry.For(async () => {
            var getMerchantResult = await this.TransactionProcessorClient.GetMerchant(accessToken, estateDetails.EstateId, merchant.MerchantId, CancellationToken.None);
            getMerchantResult.IsSuccess().ShouldBeTrue(getMerchantResult.GetErrorMessage());
            MerchantResponse? merchantResponse = getMerchantResult.Data;
            merchantResponse.ShouldNotBeNull();

            MerchantOperatorResponse? operatorResponse = merchantResponse.Operators.SingleOrDefault(c => c.OperatorId == operatorId);
            operatorResponse.ShouldNotBeNull();
            operatorResponse.IsDeleted.ShouldBeTrue();
        });
    }

}
