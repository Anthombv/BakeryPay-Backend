using BakeryPay.Backend.DTOs.Auth;
using BakeryPay.Backend.DTOs.Payments;
using BakeryPay.Backend.DTOs.Providers;
using BakeryPay.Backend.DTOs.Roles;
using BakeryPay.Backend.Entities;
using BakeryPay.Backend.Enums;
using BakeryPay.Backend.Interfaces.Repositories;
using BakeryPay.Backend.Interfaces.Services;
using BakeryPay.Backend.Security;
using BakeryPay.Backend.Security.Contracts;
using BakeryPay.Backend.Services;
using BakeryPay.Backend.Shared.Common;
using Xunit;

namespace BakeryPay.Backend.UnitTests.Services;

public class PaymentServiceTests
{
    // Prepara un proveedor y un usuario en repositorios simulados y registra un pago válido.
    // Comprueba que se normaliza la referencia, se guardan los cambios y se registra la notificación.
    [Fact(DisplayName = "Registro correcto de pago guarda el pago y genera la notificacion")]
    [Trait("Tipo", "Unitaria")]
    public async Task CreateAsync_ShouldCreatePaymentAndNormalizeReference_WhenDataIsValid()
    {
        var user = new User
        {
            FirstName = "Maria",
            LastName = "Lopez",
            IdentificationNumber = "1717171717",
            Email = "maria@bakerypay.com",
            Phone = "0988888888",
            IsActive = true
        };

        var provider = new Provider
        {
            BusinessName = "Proveedor ABC",
            ContactName = "Carlos Ruiz",
            Email = "proveedor@correo.com",
            TaxId = "0999999999001",
            Code = "PRV-001",
            ContactIdentificationNumber = "1111111111",
            Phone = "0977777777",
            IsActive = true
        };

        var paymentRepository = new FakePaymentRepository();
        var notificationRepository = new FakeNotificationRepository();
        var unitOfWork = new FakeUnitOfWork();
        var emailSender = new FakeEmailSender { Result = EmailSendResult.Sent() };

        // Prepara el PaymentService real con repositorios simulados y un remitente de prueba.
        // Así el servicio puede buscar al usuario y al proveedor y registrar el pago en memoria.
        var service = CreateService(
            paymentRepository: paymentRepository,
            providerRepository: new FakeProviderRepository { ProviderById = provider },
            userRepository: new FakeUserRepository { UserById = user },
            notificationRepository: notificationRepository,
            emailSender: emailSender,
            unitOfWork: unitOfWork);

        var dto = new CreatePaymentDto
        {
            ProviderId = provider.Id,
            Amount = 152.56M,
            Currency = " usd ",
            PaymentDateUtc = DateTime.UtcNow,
            ReferenceNumber = " ref-003 ",
            Description = "  Pago por harina  ",
            Status = PaymentStatus.Pending
        };

        // Ejecución. CreateAsync es el método real del servicio de pagos. Recibe el usuario y los datos del pago.
        var result = await service.CreateAsync(user.Id, dto);

        // True exige que el servicio haya aceptado el pago. Si lo rechazó, se muestra su motivo.
        Assert.True(result.Success, $"Se esperaba registrar el pago {dto.ReferenceNumber.Trim()}. El servicio respondió: {result.Message} (usuario activo: {user.IsActive}, proveedor activo: {provider.IsActive}).");
        // NotNull comprueba que el servicio devolvió los datos del pago creado.
        Assert.NotNull(result.Data);
        // Equal compara el valor esperado (izquierda) con el devuelto (derecha). La referencia debe quedar sin espacios y en mayúsculas.
        Assert.Equal("REF-003", result.Data!.ReferenceNumber);
        // La moneda también debe quedar sin espacios y en mayúsculas.
        Assert.Equal("USD", result.Data.Currency);
        // El pago devuelto debe mostrar el nombre del proveedor elegido.
        Assert.Equal("Proveedor ABC", result.Data.ProviderName);
        // El pago devuelto debe identificar a la persona que lo registró.
        Assert.Equal("Maria Lopez", result.Data.RegisteredByFullName);
        // Contains comprueba que el mensaje incluye la confirmación del registro.
        Assert.Contains("Pago registrado correctamente.", result.Message);
        // El repositorio simulado debe haber recibido exactamente un pago.
        Assert.True(paymentRepository.AddedPayments.Count == 1, $"Se esperaba guardar un pago. Pagos guardados: {paymentRepository.AddedPayments.Count}.");
        // El repositorio simulado debe haber recibido exactamente una notificación para el proveedor.
        Assert.True(notificationRepository.AddedNotifications.Count == 1, $"Se esperaba guardar una notificación de pago. Notificaciones guardadas: {notificationRepository.AddedNotifications.Count}.");
        // El servicio debe haber llamado una sola vez a SaveChangesAsync para confirmar los cambios.
        Assert.Equal(1, unitOfWork.SaveChangesCalls);
    }

    private static PaymentService CreateService(
        FakePaymentRepository? paymentRepository = null,
        FakeProviderRepository? providerRepository = null,
        FakeUserRepository? userRepository = null,
        FakeNotificationRepository? notificationRepository = null,
        FakeEmailSender? emailSender = null,
        FakeUnitOfWork? unitOfWork = null)
    {
        // Construye el servicio que usa la aplicación, con las dependencias que proporciona la prueba.
        return new PaymentService(
            paymentRepository ?? new FakePaymentRepository(),
            providerRepository ?? new FakeProviderRepository(),
            userRepository ?? new FakeUserRepository(),
            notificationRepository ?? new FakeNotificationRepository(),
            emailSender ?? new FakeEmailSender(),
            unitOfWork ?? new FakeUnitOfWork());
    }

    private sealed class FakePaymentRepository : IPaymentRepository
    {
        public List<Payment> AddedPayments { get; } = new();
        public List<Payment> AllPayments { get; } = new();
        public Payment? PaymentById { get; set; }
        public bool ReferenceExistsResult { get; set; }

        public Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(PaymentById);

        public Task<IReadOnlyList<Payment>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Payment>>(AllPayments);

        public Task AddAsync(Payment entity, CancellationToken cancellationToken = default)
        {
            AddedPayments.Add(entity);
            AllPayments.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(Payment entity)
        {
            PaymentById = entity;
        }

        public void Remove(Payment entity)
        {
        }

        public Task<IReadOnlyList<Payment>> GetByProviderIdAsync(Guid providerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Payment>>(AllPayments.Where(x => x.ProviderId == providerId).ToList());

        public Task<IReadOnlyList<Payment>> GetRecentPaymentsAsync(int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Payment>>(AllPayments.Take(take).ToList());

        public Task<bool> ReferenceExistsAsync(string referenceNumber, CancellationToken cancellationToken = default) =>
            Task.FromResult(ReferenceExistsResult);
    }

    private sealed class FakeProviderRepository : IProviderRepository
    {
        public Provider? ProviderById { get; set; }

        public Task<Provider?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(ProviderById);

        public Task<IReadOnlyList<Provider>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Provider>>(ProviderById is null ? [] : [ProviderById]);

        public Task AddAsync(Provider entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Update(Provider entity) { }
        public void Remove(Provider entity) { }
        public Task<bool> TaxIdExistsAsync(string taxId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> TaxIdExistsAsync(string taxId, Guid excludingProviderId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<Provider?> GetByCodeAndTaxIdAsync(string code, string taxId, CancellationToken cancellationToken = default) => Task.FromResult<Provider?>(null);
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        public User? UserById { get; set; }

        public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(UserById);

        public Task<IReadOnlyList<User>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<User>>(UserById is null ? [] : [UserById]);

        public Task AddAsync(User entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Update(User entity) => UserById = entity;
        public void Remove(User entity) { }
        public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);
        public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> EmailExistsAsync(string email, Guid excludingUserId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> IdentificationExistsAsync(string identificationNumber, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> ExistsByRoleIdAsync(Guid roleId, Guid? excludingUserId = null, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }

    private sealed class FakeNotificationRepository : INotificationRepository
    {
        public List<Notification> AddedNotifications { get; } = new();

        public Task<Notification?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Notification?>(null);

        public Task<IReadOnlyList<Notification>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Notification>>(AddedNotifications);

        public Task AddAsync(Notification entity, CancellationToken cancellationToken = default)
        {
            AddedNotifications.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(Notification entity)
        {
        }

        public void Remove(Notification entity)
        {
        }

        public Task<IReadOnlyList<Notification>> GetByProviderIdAsync(Guid providerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Notification>>(AddedNotifications.Where(x => x.ProviderId == providerId).ToList());

        public Task<int> CountUnreadByProviderIdAsync(Guid providerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(AddedNotifications.Count(x => x.ProviderId == providerId && !x.IsRead));
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCalls { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCalls++;
            return Task.FromResult(1);
        }
    }

    internal sealed class FakeEmailSender : IEmailSender
    {
        public EmailSendResult Result { get; set; } = EmailSendResult.NotConfigured("SMTP no configurado.");

        public Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result);
    }
}

public class ProviderServiceTests
{
    // Prepara el rol Proveedor y registra una empresa con los datos de su contacto.
    // Comprueba que se guardan el proveedor y su cuenta vinculada, con una contraseña temporal protegida.
    [Fact(DisplayName = "Registrar proveedor guarda sus datos y crea su cuenta de acceso")]
    [Trait("Tipo", "Unitaria")]
    public async Task CreateAsync_ShouldStoreProviderAndAccount_WhenDataIsValid()
    {
        var providers = new FakeProviderRepository();
        var users = new AuthServiceTests.FakeUserRepository();
        var role = new Role { Name = "Provider" };
        var roles = new RoleServiceTests.FakeRoleRepository(role);
        var unitOfWork = new RoleServiceTests.FakeUnitOfWork();
        var hasher = new PasswordHasher();
        // El ProviderService real recibe repositorios simulados para el proveedor, su cuenta y su rol.
        // Usa el mismo generador de hash de la aplicación y simula el envío del correo.
        var service = new ProviderService(providers, users, roles, unitOfWork, hasher, new PaymentServiceTests.FakeEmailSender());

        // Ejecución. CreateAsync es el método real del servicio de proveedores. Recibe los datos del formulario.
        var result = await service.CreateAsync(new CreateProviderDto
        {
            Code = "PRV-001",
            BusinessName = "Distribuidora La Espiga",
            TaxId = "1790012345001",
            ContactFirstName = "Carlos",
            ContactLastName = "Perez",
            ContactIdentificationNumber = "1712345678",
            ContactEmail = "PROVEEDOR@correo.com",
            ContactPhone = "0991234567"
        });

        // True comprueba que el servicio aceptó el registro. Si lo rechazó, se muestra su motivo.
        Assert.True(result.Success, $"Se esperaba registrar el proveedor. El servicio respondió: {result.Message}");
        // NotNull comprueba que la respuesta contiene los datos del registro.
        Assert.NotNull(result.Data);
        // Single exige que el repositorio haya recibido un solo proveedor y devuelve ese proveedor.
        var provider = Assert.Single(providers.AddedProviders);
        // También debe haberse creado una sola cuenta para el contacto.
        var user = Assert.Single(users.AddedUsers);
        // El código guardado debe coincidir con el que se envió en el formulario.
        Assert.Equal("PRV-001", provider.Code);
        // El RUC guardado debe coincidir con el del proveedor.
        Assert.Equal("1790012345001", provider.TaxId);
        // El correo guardado debe quedar en minúsculas.
        Assert.Equal("proveedor@correo.com", provider.Email);
        // La cuenta debe quedar vinculada al proveedor que se acaba de crear.
        Assert.Equal(provider.Id, user.ProviderId);
        // La cuenta debe tener asignado el rol Proveedor.
        Assert.Equal(role.Id, user.RoleId);
        // La respuesta debe identificar la misma cuenta que recibió el repositorio.
        Assert.Equal(user.Id, result.Data.UserId);
        // La cuenta debe exigir un cambio de contraseña al ingresar.
        Assert.True(user.MustChangePassword);
        // El verificador comprueba que la contraseña temporal devuelta coincide con el hash guardado en la cuenta.
        Assert.True(hasher.Verify(result.Data.TemporaryPassword, user.PasswordHash));
        // El servicio debe confirmar el guardado una sola vez.
        Assert.Equal(1, unitOfWork.SaveChangesCalls);
    }

    private sealed class FakeProviderRepository : IProviderRepository
    {
        public List<Provider> AddedProviders { get; } = [];

        public Task<Provider?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(AddedProviders.FirstOrDefault(x => x.Id == id));

        public Task<IReadOnlyList<Provider>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Provider>>(AddedProviders);

        public Task AddAsync(Provider entity, CancellationToken cancellationToken = default)
        {
            AddedProviders.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(Provider entity) { }
        public void Remove(Provider entity) { }
        public Task<bool> TaxIdExistsAsync(string taxId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> TaxIdExistsAsync(string taxId, Guid excludingProviderId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<Provider?> GetByCodeAndTaxIdAsync(string code, string taxId, CancellationToken cancellationToken = default) => Task.FromResult<Provider?>(null);
    }
}

public class AuthServiceTests
{
    // Prepara una cuenta con una contraseña protegida y envía el correo con mayúsculas y espacios.
    // Comprueba que el servicio normaliza el correo, valida la contraseña y devuelve la sesión del usuario.
    [Fact(DisplayName = "Iniciar sesión con correo y contraseña válidos devuelve una sesión")]
    [Trait("Tipo", "Unitaria")]
    public async Task LoginAsync_ShouldReturnSession_WhenCredentialsAreValid()
    {
        const string password = "ClaveDePrueba123";
        var hasher = new PasswordHasher();
        var user = new User { Email = "cajera@bakerypay.test", PasswordHash = hasher.Hash(password) };
        // El AuthService real recibe la cuenta del repositorio simulado y comprueba su clave con el hasher real.
        // El token viene de un generador simulado. Los argumentos null corresponden a otros flujos del servicio.
        var service = new AuthService(new FakeUserRepository(user), null!, null!, null!, hasher, new FakeJwtTokenGenerator());

        // Ejecución. LoginAsync es el método real de autenticación. Recibe un correo con espacios y mayúsculas y la clave correcta.
        var result = await service.LoginAsync(new LoginRequestDto
        {
            Email = "  CAJERA@bakerypay.test  ",
            Password = password
        });

        // True comprueba que el servicio aceptó las credenciales. Si las rechazó, se muestra su motivo.
        Assert.True(result.Success, $"Se esperaba iniciar sesión con las credenciales de prueba. El servicio respondió: {result.Message}");
        // NotNull comprueba que la respuesta contiene una sesión.
        Assert.NotNull(result.Data);
        // El identificador de la sesión debe pertenecer al usuario preparado al inicio.
        Assert.Equal(user.Id, result.Data.UserId);
        // El correo de la sesión debe coincidir con el de la cuenta registrada.
        Assert.Equal(user.Email, result.Data.Email);
        // El servicio debe devolver el token conocido que entrega el generador simulado.
        Assert.Equal("token-prueba", result.Data.Token);
    }

    internal sealed class FakeUserRepository(User? user = null) : IUserRepository
    {
        public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(id == user?.Id ? user : null);

        public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(string.Equals(email, user?.Email, StringComparison.Ordinal) ? user : null);

        public Task<IReadOnlyList<User>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<User>>(user is null ? AddedUsers : [user]);

        public List<User> AddedUsers { get; } = [];

        public Task AddAsync(User entity, CancellationToken cancellationToken = default)
        {
            AddedUsers.Add(entity);
            return Task.CompletedTask;
        }
        public void Update(User entity) { }
        public void Remove(User entity) { }
        public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> EmailExistsAsync(string email, Guid excludingUserId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> IdentificationExistsAsync(string identificationNumber, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> ExistsByRoleIdAsync(Guid roleId, Guid? excludingUserId = null, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }

    private sealed class FakeJwtTokenGenerator : IJwtTokenGenerator
    {
        public AuthResponseDto GenerateToken(User user) => new()
        {
            Token = "token-prueba",
            UserId = user.Id,
            Email = user.Email,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15)
        };
    }
}

public class RoleServiceTests
{
    // Envía el rol Auditor con una descripción válida a un servicio con repositorio simulado.
    // Comprueba los datos del rol guardado y que los cambios se confirman una sola vez.
    [Fact(DisplayName = "Crear rol guarda la entidad y confirma la operacion")]
    [Trait("Tipo", "Unitaria")]
    public async Task CreateAsync_ShouldStoreRole_WhenDataIsValid()
    {
        var repository = new FakeRoleRepository();
        var unitOfWork = new FakeUnitOfWork();
        // El RoleService real recibe un repositorio que registra el rol en memoria
        // y una unidad de trabajo simulada que cuenta las confirmaciones de guardado.
        var service = new RoleService(repository, unitOfWork);

        // Ejecución. CreateAsync es el método real del servicio de roles. Recibe el nombre y la descripción.
        var result = await service.CreateAsync(new CreateRoleDto
        {
            Name = "Auditor",
            Description = "Consulta reportes y movimientos"
        });

        // True comprueba que el servicio aceptó crear el rol. Si lo rechazó, se muestra su motivo.
        Assert.True(result.Success, $"Se esperaba crear el rol Auditor. El servicio respondió: {result.Message}");
        // El texto de la respuesta debe confirmar la creación del rol.
        Assert.Equal("Rol creado correctamente.", result.Message);
        // NotNull comprueba que la respuesta contiene el rol creado.
        Assert.NotNull(result.Data);
        // El nombre del rol devuelto debe ser Auditor.
        Assert.Equal("Auditor", result.Data!.Name);
        // La descripción devuelta debe coincidir con la que se envió.
        Assert.Equal("Consulta reportes y movimientos", result.Data.Description);
        // False comprueba que el rol creado es un rol común, sin la marca de rol del sistema.
        Assert.False(result.Data.IsSystemRole);
        // Single comprueba que se entregó un único rol al repositorio y lo devuelve para revisarlo.
        var storedRole = Assert.Single(repository.AddedRoles);
        // El rol recibido por el repositorio debe tener el nombre Auditor.
        Assert.Equal("Auditor", storedRole.Name);
        // El servicio debe confirmar el guardado una sola vez.
        Assert.Equal(1, unitOfWork.SaveChangesCalls);
    }

    internal sealed class FakeRoleRepository(Role? existingRole = null) : IRoleRepository
    {
        public List<Role> AddedRoles { get; } = [];

        public Task<Role?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Role?>(null);

        public Task<IReadOnlyList<Role>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Role>>(AddedRoles);

        public Task AddAsync(Role entity, CancellationToken cancellationToken = default)
        {
            AddedRoles.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(Role entity) { }
        public void Remove(Role entity) { }

        public Task<Role?> GetByNameAsync(string name, CancellationToken cancellationToken = default) =>
            Task.FromResult(existingRole?.Name == name ? existingRole : null);
    }

    internal sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCalls { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCalls++;
            return Task.FromResult(1);
        }
    }
}
