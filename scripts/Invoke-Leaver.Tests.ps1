#Requires -Version 7.0

BeforeAll {
    $script:ScriptPath = Join-Path $PSScriptRoot 'Invoke-Leaver.ps1'
}

Describe 'Invoke-Leaver.ps1' {
    It 'prints the four leaver steps in application order during -WhatIf' {
        $output = & $script:ScriptPath -UserPrincipalName 'lars.berg@nordlys.example' -WhatIf

        $output | Should -HaveCount 4
        $output[0] | Should -Be 'WhatIf: DisableAccount for lars.berg@nordlys.example'
        $output[1] | Should -Be 'WhatIf: RevokeSessions for lars.berg@nordlys.example'
        $output[2] | Should -Be 'WhatIf: RemoveGroups for lars.berg@nordlys.example'
        $output[3] | Should -Be 'WhatIf: RemoveLicenses for lars.berg@nordlys.example'
    }

    It 'does not start a live Graph run during -WhatIf' {
        $output = & $script:ScriptPath -UserPrincipalName 'lars.berg@nordlys.example' -WhatIf
        $output | Should -Not -Contain 'DisableAccount for lars.berg@nordlys.example'
        $output | ForEach-Object { $_ | Should -Match '^WhatIf: ' }
    }

    It 'declares SupportsShouldProcess and requires a UPN' {
        $command = Get-Command $script:ScriptPath
        $command.Parameters.Keys | Should -Contain 'UserPrincipalName'
        $command.Parameters.Keys | Should -Contain 'WhatIf'
        $command.Parameters['UserPrincipalName'].Attributes.Mandatory | Should -Contain $true
    }

    It 'does not embed a client secret or password' {
        $source = Get-Content -Raw $script:ScriptPath
        $source | Should -Not -Match 'GRAPH_CLIENT_SECRET\s*='
        $source | Should -Not -Match 'ClientSecret\s*=\s*[''"][^''"]+[''"]'
        $source | Should -Match 'GRAPH_CLIENT_SECRET'
        $source | Should -Match 'User.ReadWrite.All'
        $source | Should -Match 'GroupMember.ReadWrite.All'
        $source | Should -Match 'User.RevokeSessions.All'
    }
}
