param(
    [ValidateSet("preview", "up", "output", "destroy")]
    [string]$Action = "up"
)

$ErrorActionPreference = "Stop"
Push-Location $PSScriptRoot
try {
    $env:KEYCLOAK_URL = if ($env:KEYCLOAK_URL) { $env:KEYCLOAK_URL } else { "http://localhost:8080" }
    $env:KEYCLOAK_USER = if ($env:KEYCLOAK_USER) { $env:KEYCLOAK_USER } else { "admin" }
    $env:KEYCLOAK_PASSWORD = if ($env:KEYCLOAK_PASSWORD) { $env:KEYCLOAK_PASSWORD } else { "admin123" }

    switch ($Action) {
        "preview" { pulumi preview }
        "up"      { pulumi up --yes; pulumi stack output }
        "output"  { pulumi stack output }
        "destroy" { pulumi destroy --yes }
    }
}
finally {
    Pop-Location
}

