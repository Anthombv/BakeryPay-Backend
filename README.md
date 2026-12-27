# BakeryPay Backend

La API usa .NET 8. Para desarrollo, ejecuta en PowerShell desde esta carpeta una sola vez por equipo.

```powershell
$bytes = New-Object byte[] 64
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
@{ 'Jwt:SecretKey' = [Convert]::ToBase64String($bytes) } | ConvertTo-Json | dotnet user-secrets set --project BakeryPay.Backend
```

En producción configura `Jwt__SecretKey` con una clave aleatoria independiente en el gestor de secretos del servidor. Mantén las claves fuera de Git. Al cambiar la clave, los usuarios deben iniciar sesión de nuevo.
