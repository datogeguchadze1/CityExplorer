using System.Net;
using System.Net.Http.Json;
using Lantern.Api.Data.Entities;
using Lantern.Api.Dtos;
using Lantern.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Tests;

/// <summary>Sign-up needs an invite code (the closed beta), and an admin address is configured.</summary>
public class InviteFactory : LanternFactory
{
    public const string AdminEmail = "boss@lantern.test";

    protected override Dictionary<string, string?> ExtraSettings() => new()
    {
        ["Auth:RequireInviteCode"] = "true",
        ["Admin:Email"] = AdminEmail,
    };

    /// <summary>Adds a code straight to the database (how the very first admin gets in).</summary>
    public async Task<InviteCode> SeedCodeAsync(int maxUses = 1, DateTime? expiresAt = null, bool active = true)
    {
        var code = new InviteCode { Code = InviteService.NewCode(), MaxUses = maxUses, ExpiresAt = expiresAt, IsActive = active };
        await WithDbAsync(async db =>
        {
            db.InviteCodes.Add(code);
            await db.SaveChangesAsync();
        });
        return code;
    }

    public Task<HttpResponseMessage> RegisterRawAsync(string email, string? code, string password = "secret1") =>
        NewClient().PostAsJsonAsync("/api/auth/register", new { email, password, inviteCode = code });

    public async Task<int> UsedAsync(string code) =>
        await WithDbAsync(db => db.InviteCodes.Where(c => c.Code == code).Select(c => c.UsedCount).SingleAsync());
}

public class InviteTests(InviteFactory factory) : IClassFixture<InviteFactory>
{
    private async Task AssertInviteRefusedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("invite_invalid", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_sign_up_screen_can_ask_whether_a_code_is_needed()
    {
        var options = await factory.NewClient().GetFromJsonAsync<AuthOptionsResponse>("/api/auth/options");

        Assert.True(options!.InviteRequired);
    }

    [Fact]
    public async Task Sign_up_without_a_code_or_with_a_wrong_code_is_refused()
    {
        await AssertInviteRefusedAsync(await factory.RegisterRawAsync(LanternFactory.NewEmail(), null));
        await AssertInviteRefusedAsync(await factory.RegisterRawAsync(LanternFactory.NewEmail(), ""));
        await AssertInviteRefusedAsync(await factory.RegisterRawAsync(LanternFactory.NewEmail(), "nonsense"));
        await AssertInviteRefusedAsync(await factory.RegisterRawAsync(LanternFactory.NewEmail(), "AAAA-BBBB"));
    }

    [Fact]
    public async Task A_valid_code_creates_the_account_and_is_then_used_up()
    {
        var invite = await factory.SeedCodeAsync();
        var email = LanternFactory.NewEmail();

        var ok = await factory.RegisterRawAsync(email, invite.Code);

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(1, await factory.UsedAsync(invite.Code));
        await AssertInviteRefusedAsync(await factory.RegisterRawAsync(LanternFactory.NewEmail(), invite.Code));
    }

    [Fact]
    public async Task Codes_can_be_typed_in_lower_case_without_the_dash_or_with_spaces()
    {
        var invite = await factory.SeedCodeAsync(maxUses: 3);
        var sloppy = invite.Code.ToLowerInvariant().Replace("-", "");

        Assert.Equal(HttpStatusCode.OK, (await factory.RegisterRawAsync(LanternFactory.NewEmail(), sloppy)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await factory.RegisterRawAsync(LanternFactory.NewEmail(), $"  {invite.Code} ")).StatusCode);
        Assert.Equal(2, await factory.UsedAsync(invite.Code));
    }

    [Fact]
    public async Task A_code_with_several_uses_works_that_many_times()
    {
        var invite = await factory.SeedCodeAsync(maxUses: 3);

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.OK, (await factory.RegisterRawAsync(LanternFactory.NewEmail(), invite.Code)).StatusCode);
        await AssertInviteRefusedAsync(await factory.RegisterRawAsync(LanternFactory.NewEmail(), invite.Code));
    }

    [Fact]
    public async Task Expired_and_switched_off_codes_do_not_work()
    {
        var expired = await factory.SeedCodeAsync(expiresAt: DateTime.UtcNow.AddMinutes(-1));
        var off = await factory.SeedCodeAsync(active: false);

        await AssertInviteRefusedAsync(await factory.RegisterRawAsync(LanternFactory.NewEmail(), expired.Code));
        await AssertInviteRefusedAsync(await factory.RegisterRawAsync(LanternFactory.NewEmail(), off.Code));
    }

    [Fact]
    public async Task A_failed_sign_up_does_not_burn_the_code()
    {
        var first = await factory.SeedCodeAsync();
        var email = LanternFactory.NewEmail();
        Assert.Equal(HttpStatusCode.OK, (await factory.RegisterRawAsync(email, (await factory.SeedCodeAsync()).Code)).StatusCode);

        var duplicate = await factory.RegisterRawAsync(email, first.Code);          // email already registered
        var weak = await factory.RegisterRawAsync(LanternFactory.NewEmail(), first.Code, "123"); // password too short

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Equal(0, await factory.UsedAsync(first.Code));
        Assert.Equal(HttpStatusCode.OK, (await factory.RegisterRawAsync(LanternFactory.NewEmail(), first.Code)).StatusCode);
    }

    [Fact]
    public async Task Many_people_racing_for_the_last_slot_produce_exactly_one_account()
    {
        var invite = await factory.SeedCodeAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => factory.RegisterRawAsync(LanternFactory.NewEmail(), invite.Code)));

        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(7, results.Count(r => r.StatusCode == HttpStatusCode.BadRequest));
        Assert.Equal(1, await factory.UsedAsync(invite.Code));
    }

    [Fact]
    public async Task Logging_in_never_needs_a_code()
    {
        var email = LanternFactory.NewEmail();
        await factory.RegisterRawAsync(email, (await factory.SeedCodeAsync()).Code);

        var login = await factory.NewClient().PostAsJsonAsync("/api/auth/login", new { email, password = "secret1" });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    // ---------- the admin side ----------

    private async Task<HttpClient> AdminClientAsync()
    {
        var response = await factory.RegisterRawAsync(InviteFactory.AdminEmail, (await factory.SeedCodeAsync()).Code);
        if (response.StatusCode == HttpStatusCode.BadRequest || response.StatusCode == HttpStatusCode.Conflict)
            response = await factory.NewClient().PostAsJsonAsync("/api/auth/login", new { email = InviteFactory.AdminEmail, password = "secret1" });
        response.EnsureSuccessStatusCode();
        return factory.NewClient((await response.Content.ReadFromJsonAsync<AuthBody>())!.Token);
    }

    [Fact]
    public async Task Only_admins_can_manage_invites()
    {
        var player = await factory.RegisterAsyncWithInvite();

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.NewClient().GetAsync("/api/admin/invites")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.Client.GetAsync("/api/admin/invites")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await player.Client.PostAsJsonAsync("/api/admin/invites", new CreateInvitesRequest(1, 1, null, null))).StatusCode);
    }

    [Fact]
    public async Task An_admin_creates_lists_and_switches_off_codes_and_they_really_work()
    {
        var admin = await AdminClientAsync();

        var created = await admin.PostAsJsonAsync("/api/admin/invites", new CreateInvitesRequest(3, 1, "for Nika", 30));
        var codes = (await created.Content.ReadFromJsonAsync<List<InviteDto>>())!;

        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal(3, codes.Count);
        Assert.All(codes, c =>
        {
            Assert.Matches("^[A-Z2-9]{4}-[A-Z2-9]{4}$", c.Code);
            Assert.Equal("for Nika", c.Note);
            Assert.NotNull(c.ExpiresAt);
        });
        Assert.Equal(3, codes.Select(c => c.Code).Distinct().Count());

        Assert.Equal(HttpStatusCode.OK, (await factory.RegisterRawAsync(LanternFactory.NewEmail(), codes[0].Code)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/invites/{codes[1].Id}")).StatusCode);
        await AssertInviteRefusedAsync(await factory.RegisterRawAsync(LanternFactory.NewEmail(), codes[1].Code));

        var listed = (await admin.GetFromJsonAsync<List<InviteDto>>("/api/admin/invites"))!;
        Assert.Equal(1, listed.Single(c => c.Id == codes[0].Id).UsedCount);
        Assert.False(listed.Single(c => c.Id == codes[1].Id).IsActive);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"/api/admin/invites/{Guid.NewGuid()}")).StatusCode);
    }

    [Theory]
    [InlineData(0, 1, null)]
    [InlineData(51, 1, null)]
    [InlineData(1, 0, null)]
    [InlineData(1, 1001, null)]
    [InlineData(1, 1, 0)]
    [InlineData(1, 1, 400)]
    public async Task Silly_requests_are_refused(int count, int maxUses, int? days)
    {
        var admin = await AdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/admin/invites", new CreateInvitesRequest(count, maxUses, null, days));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

public class InviteCodeFormatTests
{
    [Theory]
    [InlineData("abcd-efgh", "ABCD-EFGH")]
    [InlineData("abcdefgh", "ABCD-EFGH")]
    [InlineData("  ab cd - ef gh ", "ABCD-EFGH")]
    [InlineData("ABCD-EFGH", "ABCD-EFGH")]
    public void Typed_codes_are_normalised(string typed, string expected) =>
        Assert.Equal(expected, InviteService.Normalize(typed));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("abcd-efgh-ijkl")]
    public void Anything_else_is_not_a_code(string? typed) => Assert.Null(InviteService.Normalize(typed));

    [Fact]
    public void Generated_codes_avoid_look_alike_characters_and_are_all_different()
    {
        var codes = Enumerable.Range(0, 500).Select(_ => InviteService.NewCode()).ToList();

        Assert.Equal(500, codes.Distinct().Count());
        Assert.All(codes, c => Assert.Matches("^[A-HJKMNP-Z2-9]{4}-[A-HJKMNP-Z2-9]{4}$", c));
        Assert.All(codes, c => Assert.Equal(c, InviteService.Normalize(c)));
    }
}

public static class InviteFactoryExtensions
{
    public static async Task<TestPlayer> RegisterAsyncWithInvite(this InviteFactory factory)
    {
        var email = LanternFactory.NewEmail();
        var response = await factory.RegisterRawAsync(email, (await factory.SeedCodeAsync()).Code);
        response.EnsureSuccessStatusCode();
        var token = (await response.Content.ReadFromJsonAsync<AuthBody>())!.Token;
        return new TestPlayer(email, "secret1", token, factory.NewClient(token));
    }
}
