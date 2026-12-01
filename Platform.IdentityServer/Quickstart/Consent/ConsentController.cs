using Duende.IdentityServer.Models;
using Duende.IdentityServer.Services;
using Microsoft.AspNetCore.Mvc;

namespace Platform.IdentityServer.Quickstart.Consent;

[SecurityHeaders]
public class ConsentController : Controller
{
    private readonly IIdentityServerInteractionService _interaction;

    public ConsentController(IIdentityServerInteractionService interaction)
    {
        _interaction = interaction;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string returnUrl)
    {
        var request = await _interaction.GetAuthorizationContextAsync(returnUrl);
        if (request != null)
        {
            var vm = new ConsentViewModel
            {
                ReturnUrl = returnUrl,
                ClientName = request.Client.ClientName ?? request.Client.ClientId,
                IdentityScopes = request.ValidatedResources.Resources.IdentityResources.Select(s => new ScopeViewModel
                {
                    Value = s.Name,
                    DisplayName = s.DisplayName ?? s.Name,
                    Checked = true
                }),
                ApiScopes = request.ValidatedResources.Resources.ApiScopes.Select(s => new ScopeViewModel
                {
                    Value = s.Name,
                    DisplayName = s.DisplayName ?? s.Name,
                    Checked = true
                })
            };
            return View(vm);
        }

        return View("Error");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ConsentInputModel model)
    {
        var request = await _interaction.GetAuthorizationContextAsync(model.ReturnUrl);
        if (request == null) return View("Error");

        ConsentResponse? grantedConsent = null;

        if (model.Button == "no")
        {
            grantedConsent = new ConsentResponse { Error = AuthorizationError.AccessDenied };
        }
        else if (model.Button == "yes")
        {
            grantedConsent = new ConsentResponse
            {
                RememberConsent = model.RememberConsent,
                ScopesValuesConsented = model.ScopesConsented ?? Enumerable.Empty<string>()
            };
        }

        if (grantedConsent != null)
        {
            await _interaction.GrantConsentAsync(request, grantedConsent);
            return Redirect(model.ReturnUrl);
        }

        return View("Error");
    }
}

