#Requires -Version 7.0
<#
.SYNOPSIS
    Offboard an Entra ID user: disable, revoke sessions, remove groups, remove licences.

.DESCRIPTION
    Same step order as the web app leaver flow. Use -WhatIf to print the plan
    without calling Microsoft Graph. A live run uses the Microsoft.Graph module
    and least-privilege permissions. Secrets are never stored in this script;
    app-only auth reads GRAPH_TENANT_ID, GRAPH_CLIENT_ID and GRAPH_CLIENT_SECRET
    from the environment.

.PARAMETER UserPrincipalName
    UPN of the user to offboard.

.EXAMPLE
    ./scripts/Invoke-Leaver.ps1 -UserPrincipalName lars.berg@nordlys.example -WhatIf
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string]$UserPrincipalName
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$script:LeaverSteps = @(
    'DisableAccount',
    'RevokeSessions',
    'RemoveGroups',
    'RemoveLicenses'
)

function Get-LeaverGraphScopes {
    @(
        'User.ReadWrite.All',
        'GroupMember.ReadWrite.All',
        'User.RevokeSessions.All'
    )
}

function Connect-LeaverGraph {
    if (-not (Get-Command Connect-MgGraph -ErrorAction SilentlyContinue)) {
        throw 'Microsoft.Graph is required for a live leaver run. Install-Module Microsoft.Graph -Scope CurrentUser'
    }

    if (Get-Command Get-MgContext -ErrorAction SilentlyContinue) {
        $context = Get-MgContext
        if ($null -ne $context) {
            return
        }
    }

    $tenantId = $env:GRAPH_TENANT_ID
    $clientId = $env:GRAPH_CLIENT_ID
    $clientSecret = $env:GRAPH_CLIENT_SECRET

    if ($tenantId -and $clientId -and $clientSecret) {
        $secureSecret = ConvertTo-SecureString $clientSecret -AsPlainText -Force
        $credential = [System.Management.Automation.PSCredential]::new($clientId, $secureSecret)
        Connect-MgGraph -TenantId $tenantId -ClientSecretCredential $credential -NoWelcome | Out-Null
        return
    }

    Connect-MgGraph -Scopes (Get-LeaverGraphScopes) -NoWelcome | Out-Null
}

function Invoke-LeaverPlan {
    param([string]$UserPrincipalName)

    foreach ($step in $script:LeaverSteps) {
        Write-Output "WhatIf: $step for $UserPrincipalName"
    }
}

function Invoke-LeaverLive {
    param([string]$UserPrincipalName)

    Connect-LeaverGraph

    $user = Get-MgUser -UserId $UserPrincipalName -Property Id, UserPrincipalName, AccountEnabled, DisplayName
    if ($null -eq $user) {
        throw "User '$UserPrincipalName' was not found."
    }

    Write-Output "DisableAccount for $($user.UserPrincipalName)"
    Update-MgUser -UserId $user.Id -AccountEnabled:$false

    Write-Output "RevokeSessions for $($user.UserPrincipalName)"
    Revoke-MgUserSignInSession -UserId $user.Id | Out-Null

    Write-Output "RemoveGroups for $($user.UserPrincipalName)"
    $memberships = @(Get-MgUserMemberOf -UserId $user.Id -All)
    foreach ($membership in $memberships) {
        $odataType = $membership.AdditionalProperties['@odata.type']
        if ($odataType -eq '#microsoft.graph.group') {
            Remove-MgGroupMemberByRef -GroupId $membership.Id -DirectoryObjectId $user.Id
        }
    }

    Write-Output "RemoveLicenses for $($user.UserPrincipalName)"
    $licensedUser = Get-MgUser -UserId $user.Id -Property AssignedLicenses
    $skuIds = @($licensedUser.AssignedLicenses | ForEach-Object { $_.SkuId })
    if ($skuIds.Count -gt 0) {
        Set-MgUserLicense -UserId $user.Id -AddLicenses @() -RemoveLicenses $skuIds | Out-Null
    }
}

if (-not $PSCmdlet.ShouldProcess($UserPrincipalName, 'Offboard user: disable, revoke sessions, remove groups and licences')) {
    Invoke-LeaverPlan -UserPrincipalName $UserPrincipalName
    return
}

Invoke-LeaverLive -UserPrincipalName $UserPrincipalName
