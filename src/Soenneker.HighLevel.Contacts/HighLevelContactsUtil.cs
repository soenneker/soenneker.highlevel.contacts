using Microsoft.Extensions.Logging;
using System;
using Microsoft.Kiota.Abstractions.Serialization;
using Microsoft.Kiota.Serialization.Json;
using Soenneker.HighLevel.Contacts.Abstract;
using System.IO;
using System.Threading.Tasks;
using System.Threading;
using Microsoft.Extensions.Configuration;
using Soenneker.Extensions.String;
using Soenneker.Extensions.ValueTask;
using Soenneker.Extensions.Task;
using Soenneker.HighLevel.ClientUtil.Abstract;
using Soenneker.HighLevel.OpenApiClient;
using Soenneker.HighLevel.OpenApiClient.Models;

namespace Soenneker.HighLevel.Contacts;

/// <inheritdoc cref="IHighLevelContactsUtil" />
public sealed class HighLevelContactsUtil : IHighLevelContactsUtil
{
    private static readonly Action<ILogger, string?, string?, Exception?> _logUpsert =
        LoggerMessage.Define<string?, string?>(LogLevel.Debug, default, "Upserting contact ({email}) to High Level location ({LocationId})...", new LogDefineOptions { SkipEnabledCheck = true });

    private static readonly Action<ILogger, string?, Exception?> _logGetById =
        LoggerMessage.Define<string?>(LogLevel.Debug, default, "Getting contact from High Level with ID ({ContactId})...", new LogDefineOptions { SkipEnabledCheck = true });

    private static readonly Action<ILogger, string?, string?, Exception?> _logGetByEmail =
        LoggerMessage.Define<string?, string?>(LogLevel.Debug, default, "Getting contact from High Level with email ({Email}) in location ({LocationId})...", new LogDefineOptions { SkipEnabledCheck = true });

    private static readonly Action<ILogger, string?, Exception?> _logUpdate =
        LoggerMessage.Define<string?>(LogLevel.Debug, default, "Updating contact ({ContactId}) in High Level...", new LogDefineOptions { SkipEnabledCheck = true });

    private static readonly Action<ILogger, string?, Exception?> _logDelete =
        LoggerMessage.Define<string?>(LogLevel.Warning, default, "Deleting contact ({ContactId}) from High Level...");

    private static readonly JsonParseNodeFactory _parseNodeFactory = new();

    private readonly IHighLevelClientUtil _highLevelClient;
    private readonly ILogger<HighLevelContactsUtil> _logger;

    private readonly bool _log;

    public HighLevelContactsUtil(IHighLevelClientUtil highLevelClient, ILogger<HighLevelContactsUtil> logger, IConfiguration config)
    {
        _highLevelClient = highLevelClient;
        _logger = logger;

        _log = config.GetValue<bool>("HighLevel:LogEnabled");
    }

    public async ValueTask<UpsertContactsSuccessfulResponseDto?> Upsert(string apiKey, UpsertContactDto contact, CancellationToken cancellationToken = default)
    {
        contact.Email = contact.Email?.ToLowerInvariantFast();

        if (_log && _logger.IsEnabled(LogLevel.Debug))
            _logUpsert(_logger, contact.Email, contact.LocationId, null);

        HighLevelOpenApiClient client = await _highLevelClient.Get(apiKey, cancellationToken).NoSync();

        return await client.Contacts.Upsert.PostAsync(contact, cancellationToken: cancellationToken).NoSync();
    }

    public async ValueTask<ContactsSearchSuccessfulResponseDto?> Search(string apiKey, ContactsSearchContactsAdvancedRequest searchBody,
        CancellationToken cancellationToken = default)
    {
        if (_log)
            _logger.LogDebug("Searching for contacts in High Level...");

        HighLevelOpenApiClient client = await _highLevelClient.Get(apiKey, cancellationToken).NoSync();

        Stream? response = await client.Contacts.Search.PostAsync(searchBody, cancellationToken: cancellationToken).NoSync();

        if (response is null)
            return null;

        await using (response)
        {
            IParseNode root = await _parseNodeFactory.GetRootParseNodeAsync("application/json", response, cancellationToken).NoSync();
            return root.GetObjectValue(ContactsSearchSuccessfulResponseDto.CreateFromDiscriminatorValue);
        }
    }

    public async ValueTask<ContactsByIdSuccessfulResponseDto?> GetById(string apiKey, string contactId, CancellationToken cancellationToken = default)
    {
        if (_log && _logger.IsEnabled(LogLevel.Debug))
            _logGetById(_logger, contactId, null);

        HighLevelOpenApiClient client = await _highLevelClient.Get(apiKey, cancellationToken).NoSync();

        return await client.Contacts[contactId].GetAsync(cancellationToken: cancellationToken).NoSync();
    }

    public async ValueTask<ContactsSearchSchema?> GetByEmail(string apiKey, string email, string locationId, CancellationToken cancellationToken = default)
    {
        email = email.ToLowerInvariantFast();

        if (_log && _logger.IsEnabled(LogLevel.Debug))
            _logGetByEmail(_logger, email, locationId, null);

        var searchBody = new ContactsSearchContactsAdvancedRequest
        {
            AdditionalData =
            {
                ["locationId"] = locationId,
                ["query"] = email,
                ["limit"] = 1
            }
        };

        ContactsSearchSuccessfulResponseDto? response = await Search(apiKey, searchBody, cancellationToken).NoSync();
        return response?.Contacts is { Count: > 0 } contacts ? contacts[0] : null;
    }

    public async ValueTask<UpdateContactsSuccessfulResponseDto?> Update(string apiKey, string contactId, UpdateContactDto updateDto,
        CancellationToken cancellationToken = default)
    {
        updateDto.Email = updateDto.Email?.ToLowerInvariantFast();

        if (_log && _logger.IsEnabled(LogLevel.Debug))
            _logUpdate(_logger, contactId, null);

        HighLevelOpenApiClient client = await _highLevelClient.Get(apiKey, cancellationToken).NoSync();

        return await client.Contacts[contactId].PutAsync(updateDto, cancellationToken: cancellationToken).NoSync();
    }

    public async ValueTask<DeleteContactsSuccessfulResponseDto?> Delete(string apiKey, string contactId, CancellationToken cancellationToken = default)
    {
        if (_log)
            _logDelete(_logger, contactId, null);

        HighLevelOpenApiClient client = await _highLevelClient.Get(apiKey, cancellationToken).NoSync();

        return await client.Contacts[contactId].DeleteAsync(cancellationToken: cancellationToken).NoSync();
    }
}
