using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.UnitComponents.Handlers;
using AscendantEmpire.BackendContracts.UnitDesigns.BulkUpsertUnitComponents;
using AscendantEmpire.BackendContracts.UnitDesigns.CatalogueTransfer;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.UnitDesigns;
using AscendantEmpire.Tests.UnitDesigns.Shared;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;
using static AscendantEmpire.Tests.UnitDesigns.Shared.UnitDesignPayloads;

namespace AscendantEmpire.Tests.UnitDesigns.Catalogue;

/// <summary>
/// Pins the tag, component and global template upserts against the case-insensitive collation their codes are stored under.
/// </summary>
/// <remarks>
/// Containerised because each upsert narrows its reads to the request's codes, and the in-memory provider compares those ordinally, so it would never return the
/// differently-cased row the tests are about.
/// </remarks>
[TestFixture]
internal class UnitCatalogueCodeCollationTests : SqlServerTestBase
{
    private const string _TAG_CODE = "ranged";
    private const string _SLOT_CODE = "main-hand";
    private const string _TEMPLATE_CODE = "archer";
    private const string _SUCCESSOR_TEMPLATE_CODE = "longbowman";

    [Test, Description("A tag whose code was only re-cased matches the stored row and keeps its stored casing, instead of failing the save on the unique index.")]
    public async Task ShouldMatchTheStoredTagWhenOnlyTheCasingOfItsCodeChangedAsync()
    {
        await UpsertTagsAsync(BuildTag(_TAG_CODE));

        ServiceResult<int> result = await UpsertTagsAsync(BuildTag(_TAG_CODE.ToUpperInvariant()));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        string[] storedCodes = await context.Tags.Where(tag => tag.Code == _TAG_CODE).Select(tag => tag.Code).ToArrayAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));
            Assert.That(storedCodes, Is.EqualTo(new[] { _TAG_CODE }));
        }
    }

    [Test, Description("Two tag codes differing only in case are refused by name, rather than passing validation and colliding on the unique index.")]
    public async Task ShouldRejectTagCodesDifferingOnlyInCaseAsync()
    {
        ServiceResult<int> result = await UpsertTagsAsync(BuildTag(_TAG_CODE), BuildTag(_TAG_CODE.ToUpperInvariant()));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.Errors, Has.Some.Contains(_TAG_CODE));
        }
    }

    [Test, Description("A component re-sent with its own and its tag's codes re-cased updates the stored row and keeps its tag join, rather than inserting a duplicate.")]
    public async Task ShouldUpdateTheStoredComponentWhenOnlyTheCasingOfItsCodesChangedAsync()
    {
        await UpsertComponentsAsync([BuildWeapon(WEAPON_CODE) with { TagCodes = [_TAG_CODE] }], [BuildTag(_TAG_CODE)]);

        await UpsertComponentsAsync(
            [BuildWeapon(WEAPON_CODE.ToUpperInvariant()) with { DisplayName = "Renamed", TagCodes = [_TAG_CODE.ToUpperInvariant()] }],
            [BuildTag(_TAG_CODE.ToUpperInvariant())]);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitComponent stored = await context.UnitComponents.Include(component => component.Tags).SingleAsync(component => component.Code == WEAPON_CODE);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored.Code, Is.EqualTo(WEAPON_CODE));
            Assert.That(stored.DisplayName, Is.EqualTo("Renamed"));
            Assert.That(stored.Tags, Has.Count.EqualTo(1));
        }
    }

    [Test, Description("A slot sent without its id and with its code re-cased keeps its row, since replacing it would strip the fitted component from every saved template.")]
    public async Task ShouldKeepTheSlotRowWhenOnlyTheCasingOfItsCodeChangedAsync()
    {
        await UpsertComponentsAsync([BuildBodyWithSlots(BuildSlotDto("Main Hand", nameof(ComponentType.Weapon), code: _SLOT_CODE))]);

        int originalSlotId = await ReadSlotIdAsync();

        await UpsertComponentsAsync([BuildBodyWithSlots(BuildSlotDto("Main Hand", nameof(ComponentType.Weapon), code: _SLOT_CODE.ToUpperInvariant()))]);

        Assert.That(await ReadSlotIdAsync(), Is.EqualTo(originalSlotId));
    }

    [Test, Description("Supersession links naming one predecessor in two casings are reconciled as one set, since two sets would each delete the other's links.")]
    public async Task ShouldKeepEverySupersessionWhenThePredecessorIsNamedInTwoCasingsAsync()
    {
        UnitComponentDto[] weapons = [BuildWeapon("bow_1"), BuildWeapon("bow_2"), BuildWeapon("bow_3")];

        ComponentSupersessionDto[] links =
        [
            new ComponentSupersessionDto { PredecessorCode = "bow_1", SuccessorCode = "bow_2" },
            new ComponentSupersessionDto { PredecessorCode = "BOW_1", SuccessorCode = "BOW_3" }
        ];

        await UpsertComponentsAsync(weapons, supersessions: links);
        await UpsertComponentsAsync(weapons, supersessions: links);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That(await context.ComponentSupersessions.CountAsync(), Is.EqualTo(2));
    }

    [Test, Description("A template re-sent with every code re-cased updates the stored row, which needs the body, slot and fitted component to resolve as well as the template.")]
    public async Task ShouldUpdateTheStoredTemplateWhenOnlyTheCasingOfItsCodesChangedAsync()
    {
        await SeedFittableComponentsAsync();

        await UpsertTemplatesAsync(BuildTemplate(_TEMPLATE_CODE, "Archer"));

        ServiceResult<BulkUpsertGlobalUnitTemplatesResult> result = await UpsertTemplatesAsync(new CatalogueTemplateDto
        {
            Code = _TEMPLATE_CODE.ToUpperInvariant(),
            DisplayName = "Renamed",
            MapImagePath = "archer.png",
            BaseCode = BODY_CODE.ToUpperInvariant(),
            SlotComponentCodes = new Dictionary<string, string> { [_SLOT_CODE.ToUpperInvariant()] = WEAPON_CODE.ToUpperInvariant() }
        });

        Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        UnitTemplate stored = await context.UnitTemplates.Include(template => template.Components).SingleAsync(template => template.Code == _TEMPLATE_CODE);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored.Code, Is.EqualTo(_TEMPLATE_CODE));
            Assert.That(stored.DisplayName, Is.EqualTo("Renamed"));
            Assert.That(stored.Components, Has.Count.EqualTo(1));
        }
    }

    [Test, Description("A template link named in other casings is wired rather than skipped, since the template import drops an unresolved link without reporting it.")]
    public async Task ShouldWireTheTemplateSupersessionWhenItsCodesDifferInCasingAsync()
    {
        await SeedFittableComponentsAsync();

        ServiceResult<BulkUpsertGlobalUnitTemplatesResult> result = await SendTemplatesAsync(new CatalogueTemplatesDocument
        {
            Templates = [BuildTemplate(_TEMPLATE_CODE, "Archer"), BuildTemplate(_SUCCESSOR_TEMPLATE_CODE, "Longbowman")],
            TemplateSupersessions =
            [
                new CatalogueTemplateSupersessionDto
                {
                    PredecessorCode = _TEMPLATE_CODE.ToUpperInvariant(),
                    SuccessorCode = _SUCCESSOR_TEMPLATE_CODE.ToUpperInvariant()
                }
            ]
        });

        Assert.That(result.HasSucceeded, Is.True, string.Join("; ", result.Errors));

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Assert.That(await context.TemplateSupersessions.CountAsync(), Is.EqualTo(1));
    }

    private static TagDto BuildTag(string code)
    {
        return new TagDto { Code = code, DisplayName = "Ranged", TagType = TagType.Combat };
    }

    private static CatalogueTemplateDto BuildTemplate(string code, string displayName)
    {
        return new CatalogueTemplateDto
        {
            Code = code,
            DisplayName = displayName,
            MapImagePath = "archer.png",
            BaseCode = BODY_CODE,
            SlotComponentCodes = new Dictionary<string, string> { [_SLOT_CODE] = WEAPON_CODE }
        };
    }

    private async Task SeedFittableComponentsAsync()
    {
        await UpsertComponentsAsync(
        [
            BuildBodyWithSlots(BuildSlotDto("Main Hand", nameof(ComponentType.Weapon), code: _SLOT_CODE)),
            BuildWeapon(WEAPON_CODE)
        ]);
    }

    private async Task<int> ReadSlotIdAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.UnitComponentSlots.Select(slot => slot.Id).SingleAsync();
    }

    private async Task<ServiceResult<int>> UpsertTagsAsync(params TagDto[] tags)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var handler = new BulkUpsertTagsHandler(new NullLogger<BulkUpsertTagsHandler>(), context);

        return await handler.Handle(new BulkUpsertTagsRequest(tags), CancellationToken.None);
    }

    private async Task UpsertComponentsAsync(
        IReadOnlyCollection<UnitComponentDto> components,
        IReadOnlyCollection<TagDto>? tags = null,
        IReadOnlyCollection<ComponentSupersessionDto>? supersessions = null)
    {
        BulkUpsertUnitComponentsHandler handler = await DbFactory.CreateBulkUpsertHandlerAsync();

        var catalogue = new BulkUpsertUnitComponentsDto
        {
            Components = components,
            Tags = tags ?? [],
            ComponentSupersessions = supersessions ?? []
        };

        ServiceResult<BulkUpsertUnitComponentsResult> result = await handler.Handle(new BulkUpsertUnitComponentsRequest(catalogue), CancellationToken.None);

        Assert.That(result.HasSucceeded, Is.True, $"Upsert failed: {string.Join("; ", result.Errors)}");
    }

    private async Task<ServiceResult<BulkUpsertGlobalUnitTemplatesResult>> UpsertTemplatesAsync(params CatalogueTemplateDto[] templates)
    {
        return await SendTemplatesAsync(new CatalogueTemplatesDocument { Templates = templates });
    }

    private async Task<ServiceResult<BulkUpsertGlobalUnitTemplatesResult>> SendTemplatesAsync(CatalogueTemplatesDocument document)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        IMediator mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<CompileUnitTemplateRequest>(), Arg.Any<CancellationToken>()).Returns(ServiceResult<int>.Succeed(0));

        var handler = new BulkUpsertGlobalUnitTemplatesHandler(new NullLogger<BulkUpsertGlobalUnitTemplatesHandler>(), context, mediator);

        return await handler.Handle(new BulkUpsertGlobalUnitTemplatesRequest(document), CancellationToken.None);
    }
}
