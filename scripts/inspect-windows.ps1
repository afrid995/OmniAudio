# Read-only host metadata. Does not change routes, levels, devices, or drivers.
$ErrorActionPreference = 'Stop'
$audioRoot = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render'
$active = foreach ($key in Get-ChildItem -LiteralPath $audioRoot) {
    $state = Get-ItemPropertyValue -LiteralPath $key.PSPath -Name DeviceState
    if ($state -ne 1) { continue }
    $properties = Get-ItemProperty -LiteralPath ($key.PSPath + '\Properties')
    $selected = [ordered]@{ EndpointGuid = $key.PSChildName; State = $state }
    foreach ($name in @(
        '{a45c254e-df1c-4efd-8020-67d146a850e0},2',
        '{a45c254e-df1c-4efd-8020-67d146a850e0},24',
        '{b3f8fa53-0004-438e-9003-51a46e139bfc},2',
        '{b3f8fa53-0004-438e-9003-51a46e139bfc},6',
        '{12d83bd7-cf12-46be-8540-812710d3021c},3',
        '{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},0',
        '{83da6326-97a6-4088-9453-a1923f573b29},3')) {
        $selected[$name] = $properties.$name
    }
    [pscustomobject]$selected
}
$pnp = @(Get-PnpDevice -PresentOnly | Where-Object { $_.Class -in @('AudioEndpoint','MEDIA','Miracast') } |
    Select-Object Status,Class,FriendlyName,InstanceId)
$drivers = @(Get-CimInstance Win32_PnPSignedDriver | Where-Object { $_.DeviceClass -in @('MEDIA','Miracast') } |
    Select-Object DeviceName,DeviceID,DriverProviderName,DriverVersion,InfName)
[ordered]@{
    TimeUtc = [DateTime]::UtcNow.ToString('o')
    ActiveRenderRegistry = @($active)
    PresentDevices = $pnp
    AudioAndMiracastDrivers = $drivers
} | ConvertTo-Json -Depth 6
