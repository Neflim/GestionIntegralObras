-- ============================================================================
-- BASE DE DATOS DE DEMOSTRACIÓN: GestionIntegralObrasDB_Demo
-- Un solo script: crea la base, las tablas y carga datos de prueba.
-- Todas las personas, documentos, obras y proveedores son inventados.
-- Ejecutar completo en SQL Server Management Studio.
-- Para recargarla desde cero: eliminar la base _Demo y volver a ejecutarlo.
-- ============================================================================
IF DB_ID(N'GestionIntegralObrasDB_Demo') IS NULL
    CREATE DATABASE [GestionIntegralObrasDB_Demo];
GO

USE [GestionIntegralObrasDB_Demo];
GO

-- Protección: no sigue si está en otra base o si la demo ya tiene tablas
IF DB_NAME() <> N'GestionIntegralObrasDB_Demo' OR OBJECT_ID(N'dbo.Roles', N'U') IS NOT NULL
BEGIN
    RAISERROR(N'No se hizo ningún cambio: la base demo ya tiene tablas o no se pudo seleccionar.', 16, 1);
    SET NOEXEC ON;
END
GO

-- ============================================================================
-- 1. SEGURIDAD: ROLES Y USUARIOS
-- ============================================================================
CREATE TABLE dbo.Roles (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Nombre NVARCHAR(60) NOT NULL UNIQUE,
    Descripcion NVARCHAR(200) NULL
);

CREATE TABLE dbo.Usuarios (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    NombreCompleto NVARCHAR(120) NOT NULL,
    NombreUsuario NVARCHAR(60) NOT NULL UNIQUE,
    Email NVARCHAR(120) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(255) NOT NULL,
    RolId INT NOT NULL,
    Activo BIT NOT NULL DEFAULT 1,
    FechaCreacion DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    UltimoAcceso DATETIME2 NULL,
    CONSTRAINT FK_Usuarios_Roles FOREIGN KEY (RolId) REFERENCES dbo.Roles(Id)
);

-- ============================================================================
-- 2. MÓDULO DE PERSONAL Y ASISTENCIA
-- ============================================================================
CREATE TABLE dbo.Trabajadores (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Nombre NVARCHAR(80) NOT NULL,
    Apellido NVARCHAR(80) NOT NULL,
    DNI NVARCHAR(20) NOT NULL UNIQUE,
    Legajo NVARCHAR(30) NOT NULL UNIQUE,
    Sector NVARCHAR(80) NOT NULL,
    Puesto NVARCHAR(80) NOT NULL,
    FechaIngreso DATE NULL,
    FechaBaja DATE NULL,
    MotivoBaja NVARCHAR(250) NULL,
    Estado NVARCHAR(20) NOT NULL DEFAULT 'Activo', -- Activo, Inactivo, Licencia
    Observaciones NVARCHAR(500) NULL,
    FechaCreacion DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    CUIL NVARCHAR(13) NULL,
    FechaNacimiento DATE NULL,
    CONSTRAINT CK_Trabajadores_Estado CHECK (Estado IN ('Activo', 'Inactivo', 'Licencia'))
);

CREATE INDEX IX_Trabajadores_Apellido_Nombre ON dbo.Trabajadores(Apellido, Nombre);
CREATE INDEX IX_Trabajadores_Sector_Estado ON dbo.Trabajadores(Sector, Estado);

CREATE TABLE dbo.Asistencias (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    TrabajadorId INT NOT NULL,
    Fecha DATE NOT NULL,
    HoraEntrada TIME NULL,
    HoraSalida TIME NULL,
    Estado NVARCHAR(20) NOT NULL DEFAULT 'Presente', -- Presente, Ausente, Tardanza, Justificado
    UsuarioResponsableId INT NOT NULL,
    Observaciones NVARCHAR(500) NULL,
    FechaRegistro DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    FechaModificacion DATETIME2 NULL,
    UsuarioModificacionId INT NULL,
    CONSTRAINT FK_Asistencias_Trabajadores FOREIGN KEY (TrabajadorId) REFERENCES dbo.Trabajadores(Id),
    CONSTRAINT FK_Asistencias_UsuarioResp FOREIGN KEY (UsuarioResponsableId) REFERENCES dbo.Usuarios(Id),
    CONSTRAINT FK_Asistencias_UsuarioMod FOREIGN KEY (UsuarioModificacionId) REFERENCES dbo.Usuarios(Id),
    CONSTRAINT UQ_Asistencias_Trabajador_Fecha UNIQUE (TrabajadorId, Fecha),
    CONSTRAINT CK_Asistencias_Estado CHECK (Estado IN ('Presente', 'Ausente', 'Tardanza', 'Justificado'))
);

CREATE INDEX IX_Asistencias_Fecha ON dbo.Asistencias(Fecha);

-- ============================================================================
-- 3. MÓDULO DE OBRAS
-- ============================================================================
CREATE TABLE dbo.Obras (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    CodigoObra NVARCHAR(30) NOT NULL UNIQUE,
    Nombre NVARCHAR(150) NOT NULL,
    Descripcion NVARCHAR(500) NULL,
    Direccion NVARCHAR(250) NOT NULL,
    FechaInicio DATE NOT NULL,
    FechaFinalizacion DATE NULL,
    Responsable NVARCHAR(120) NOT NULL,
    Estado NVARCHAR(20) NOT NULL DEFAULT 'Activa', -- Activa, Pausada, Finalizada, Cancelada
    FechaCreacion DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    CONSTRAINT CK_Obras_Estado CHECK (Estado IN ('Activa', 'Pausada', 'Finalizada', 'Cancelada'))
);

CREATE INDEX IX_Obras_Estado ON dbo.Obras(Estado);

-- ============================================================================
-- 4. MÓDULO DE PAÑOL Y HERRAMIENTAS
-- ============================================================================
CREATE TABLE dbo.CategoriasHerramientas (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Nombre NVARCHAR(80) NOT NULL UNIQUE,
    Descripcion NVARCHAR(250) NULL,
    Activa BIT NOT NULL DEFAULT 1
);

CREATE TABLE dbo.Herramientas (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Codigo NVARCHAR(30) NOT NULL UNIQUE,
    Nombre NVARCHAR(120) NOT NULL,
    Descripcion NVARCHAR(400) NULL,
    CategoriaId INT NOT NULL,
    CantidadTotal INT NOT NULL DEFAULT 0,
    CantidadDisponible INT NOT NULL DEFAULT 0,
    Estado NVARCHAR(25) NOT NULL DEFAULT 'Operativa', -- Operativa, Mantenimiento, Baja
    Observaciones NVARCHAR(500) NULL,
    FechaCreacion DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    CONSTRAINT FK_Herramientas_Categorias FOREIGN KEY (CategoriaId) REFERENCES dbo.CategoriasHerramientas(Id),
    CONSTRAINT CK_Herramientas_Cantidades CHECK (CantidadTotal >= 0 AND CantidadDisponible >= 0 AND CantidadDisponible <= CantidadTotal),
    CONSTRAINT CK_Herramientas_Estado CHECK (Estado IN ('Operativa', 'Mantenimiento', 'Baja'))
);

CREATE INDEX IX_Herramientas_Categoria ON dbo.Herramientas(CategoriaId);

CREATE TABLE dbo.EntregasHerramientas (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    HerramientaId INT NOT NULL,
    TrabajadorId INT NOT NULL,
    ObraId INT NULL,
    Cantidad INT NOT NULL,
    CantidadDevuelta INT NOT NULL DEFAULT 0,
    FechaHoraEntrega DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    UsuarioResponsableId INT NOT NULL,
    EstadoInicial NVARCHAR(40) NOT NULL DEFAULT 'Buen estado',
    EstadoEntrega NVARCHAR(25) NOT NULL DEFAULT 'Pendiente', -- Pendiente, DevueltaParcial, DevueltaTotal, Danada, Perdida
    Observaciones NVARCHAR(500) NULL,
    CONSTRAINT FK_EntregasHerr_Herramientas FOREIGN KEY (HerramientaId) REFERENCES dbo.Herramientas(Id),
    CONSTRAINT FK_EntregasHerr_Trabajadores FOREIGN KEY (TrabajadorId) REFERENCES dbo.Trabajadores(Id),
    CONSTRAINT FK_EntregasHerr_Obras FOREIGN KEY (ObraId) REFERENCES dbo.Obras(Id),
    CONSTRAINT FK_EntregasHerr_Usuarios FOREIGN KEY (UsuarioResponsableId) REFERENCES dbo.Usuarios(Id),
    CONSTRAINT CK_EntregasHerr_Cantidad CHECK (Cantidad > 0 AND CantidadDevuelta >= 0 AND CantidadDevuelta <= Cantidad),
    CONSTRAINT CK_EntregasHerr_Estado CHECK (EstadoEntrega IN ('Pendiente', 'DevueltaParcial', 'DevueltaTotal', 'Danada', 'Perdida'))
);

CREATE INDEX IX_EntregasHerr_Estado ON dbo.EntregasHerramientas(EstadoEntrega);
CREATE INDEX IX_EntregasHerr_Obra ON dbo.EntregasHerramientas(ObraId);

CREATE TABLE dbo.DevolucionesHerramientas (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    EntregaHerramientaId INT NOT NULL,
    FechaHoraDevolucion DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    CantidadDevuelta INT NOT NULL,
    EstadoDevolucion NVARCHAR(25) NOT NULL, -- BuenEstado, Danada, Perdida
    UsuarioResponsableId INT NOT NULL,
    Observaciones NVARCHAR(500) NULL,
    CONSTRAINT FK_DevolucionesHerr_Entregas FOREIGN KEY (EntregaHerramientaId) REFERENCES dbo.EntregasHerramientas(Id),
    CONSTRAINT FK_DevolucionesHerr_Usuarios FOREIGN KEY (UsuarioResponsableId) REFERENCES dbo.Usuarios(Id),
    CONSTRAINT CK_DevolucionesHerr_Cantidad CHECK (CantidadDevuelta > 0),
    CONSTRAINT CK_DevolucionesHerr_Estado CHECK (EstadoDevolucion IN ('BuenEstado', 'Danada', 'Perdida'))
);

-- ============================================================================
-- 5. MÓDULO DE MATERIALES
-- ============================================================================
CREATE TABLE dbo.CategoriasMateriales (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Nombre NVARCHAR(80) NOT NULL UNIQUE,
    Descripcion NVARCHAR(250) NULL,
    Activa BIT NOT NULL DEFAULT 1
);

CREATE TABLE dbo.UnidadesMedida (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Nombre NVARCHAR(50) NOT NULL UNIQUE,
    Abreviatura NVARCHAR(15) NOT NULL UNIQUE,
    PermiteDecimales BIT NOT NULL DEFAULT 1,
    Activa BIT NOT NULL DEFAULT 1
);

CREATE TABLE dbo.Proveedores (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    RazonSocial NVARCHAR(150) NOT NULL,
    CUIT NVARCHAR(20) NULL,
    Telefono NVARCHAR(40) NULL,
    Email NVARCHAR(120) NULL,
    Activo BIT NOT NULL DEFAULT 1
);

CREATE TABLE dbo.Materiales (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Codigo NVARCHAR(30) NOT NULL UNIQUE,
    Nombre NVARCHAR(140) NOT NULL,
    Descripcion NVARCHAR(400) NULL,
    CategoriaId INT NOT NULL,
    UnidadMedidaId INT NOT NULL,
    StockActual DECIMAL(18,3) NOT NULL DEFAULT 0,
    StockMinimo DECIMAL(18,3) NOT NULL DEFAULT 0,
    Estado NVARCHAR(20) NOT NULL DEFAULT 'Activo', -- Activo, Inactivo
    Observaciones NVARCHAR(500) NULL,
    FechaCreacion DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    CONSTRAINT FK_Materiales_Categorias FOREIGN KEY (CategoriaId) REFERENCES dbo.CategoriasMateriales(Id),
    CONSTRAINT FK_Materiales_Unidades FOREIGN KEY (UnidadMedidaId) REFERENCES dbo.UnidadesMedida(Id),
    CONSTRAINT CK_Materiales_Stock CHECK (StockActual >= 0 AND StockMinimo >= 0),
    CONSTRAINT CK_Materiales_Estado CHECK (Estado IN ('Activo', 'Inactivo'))
);

CREATE INDEX IX_Materiales_Categoria ON dbo.Materiales(CategoriaId);
CREATE INDEX IX_Materiales_Stock ON dbo.Materiales(StockActual, StockMinimo);

CREATE TABLE dbo.MovimientosMateriales (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    MaterialId INT NOT NULL,
    TipoMovimiento NVARCHAR(25) NOT NULL, -- Ingreso, Salida, Devolucion, AjustePositivo, AjusteNegativo
    Cantidad DECIMAL(18,3) NOT NULL,
    UnidadMedidaId INT NOT NULL,
    StockAnterior DECIMAL(18,3) NOT NULL,
    StockResultante DECIMAL(18,3) NOT NULL,
    FechaHora DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    UsuarioResponsableId INT NOT NULL,
    TrabajadorId INT NULL,
    ObraId INT NULL,
    Proveedor NVARCHAR(150) NULL,
    NumeroRemito NVARCHAR(60) NULL,
    MotivoAjuste NVARCHAR(300) NULL,
    Observaciones NVARCHAR(500) NULL,
    CONSTRAINT FK_MovMat_Materiales FOREIGN KEY (MaterialId) REFERENCES dbo.Materiales(Id),
    CONSTRAINT FK_MovMat_Unidades FOREIGN KEY (UnidadMedidaId) REFERENCES dbo.UnidadesMedida(Id),
    CONSTRAINT FK_MovMat_Usuarios FOREIGN KEY (UsuarioResponsableId) REFERENCES dbo.Usuarios(Id),
    CONSTRAINT FK_MovMat_Trabajadores FOREIGN KEY (TrabajadorId) REFERENCES dbo.Trabajadores(Id),
    CONSTRAINT FK_MovMat_Obras FOREIGN KEY (ObraId) REFERENCES dbo.Obras(Id),
    CONSTRAINT CK_MovMat_Cantidad CHECK (Cantidad > 0),
    CONSTRAINT CK_MovMat_Tipo CHECK (TipoMovimiento IN ('Ingreso', 'Salida', 'Devolucion', 'AjustePositivo', 'AjusteNegativo'))
);

CREATE INDEX IX_MovMat_Fecha ON dbo.MovimientosMateriales(FechaHora);
CREATE INDEX IX_MovMat_Material ON dbo.MovimientosMateriales(MaterialId);
CREATE INDEX IX_MovMat_Obra ON dbo.MovimientosMateriales(ObraId);

-- ============================================================================
-- 6. MÓDULO DE VIANDAS Y CIERRES DIARIOS
-- ============================================================================
CREATE TABLE dbo.ViandasJornada (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Fecha DATE NOT NULL,
    Turno NVARCHAR(30) NOT NULL DEFAULT 'Almuerzo', -- Desayuno, Almuerzo, Merienda, Cena
    ViandasRecibidas INT NOT NULL DEFAULT 0,
    ViandasEntregadas INT NOT NULL DEFAULT 0,
    ViandasSobrantes INT NOT NULL DEFAULT 0,
    ViandasFaltantes INT NOT NULL DEFAULT 0,
    Cerrada BIT NOT NULL DEFAULT 0,
    FechaCierre DATETIME2 NULL,
    UsuarioCierreId INT NULL,
    Observaciones NVARCHAR(500) NULL,
    CONSTRAINT FK_ViandasJornada_UsuarioCierre FOREIGN KEY (UsuarioCierreId) REFERENCES dbo.Usuarios(Id),
    CONSTRAINT UQ_ViandasJornada_Fecha_Turno UNIQUE (Fecha, Turno),
    CONSTRAINT CK_ViandasJornada_Cantidades CHECK (ViandasRecibidas >= 0 AND ViandasEntregadas >= 0 AND ViandasSobrantes >= 0 AND ViandasFaltantes >= 0)
);

CREATE TABLE dbo.EntregasViandas (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    JornadaId INT NOT NULL,
    TrabajadorId INT NOT NULL,
    Fecha DATE NOT NULL,
    Turno NVARCHAR(30) NOT NULL DEFAULT 'Almuerzo',
    Estado NVARCHAR(25) NOT NULL DEFAULT 'Pendiente', -- Pendiente, Entregada, NoCorresponde, Incidencia
    HoraEntrega TIME NULL,
    UsuarioResponsableId INT NOT NULL,
    Observaciones NVARCHAR(500) NULL,
    FechaModificacion DATETIME2 NULL,
    CONSTRAINT FK_EntregasViandas_Jornada FOREIGN KEY (JornadaId) REFERENCES dbo.ViandasJornada(Id),
    CONSTRAINT FK_EntregasViandas_Trabajadores FOREIGN KEY (TrabajadorId) REFERENCES dbo.Trabajadores(Id),
    CONSTRAINT FK_EntregasViandas_Usuarios FOREIGN KEY (UsuarioResponsableId) REFERENCES dbo.Usuarios(Id),
    CONSTRAINT UQ_EntregasViandas_Trab_Fecha_Turno UNIQUE (TrabajadorId, Fecha, Turno),
    CONSTRAINT CK_EntregasViandas_Estado CHECK (Estado IN ('Pendiente', 'Entregada', 'NoCorresponde', 'Incidencia'))
);

CREATE INDEX IX_EntregasViandas_Fecha_Turno ON dbo.EntregasViandas(Fecha, Turno);
CREATE INDEX IX_EntregasViandas_Jornada ON dbo.EntregasViandas(JornadaId);

-- ============================================================================
-- 7. AUDITORÍA GENERAL DEL SISTEMA
-- ============================================================================
CREATE TABLE dbo.Auditoria (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    FechaHora DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    UsuarioId INT NOT NULL,
    Modulo NVARCHAR(60) NOT NULL,
    Accion NVARCHAR(60) NOT NULL,
    Entidad NVARCHAR(80) NOT NULL,
    EntidadId INT NULL,
    Detalle NVARCHAR(1000) NOT NULL,
    CONSTRAINT FK_Auditoria_Usuarios FOREIGN KEY (UsuarioId) REFERENCES dbo.Usuarios(Id)
);

CREATE INDEX IX_Auditoria_Fecha_Modulo ON dbo.Auditoria(FechaHora, Modulo);

-- Envíos de la app del celular ya recibidos: si se cortó la señal justo cuando la web contestaba,
-- la app reenvía con el mismo código y la web no lo carga dos veces (ver ActualizarBase-AppSinSenal.sql)
CREATE TABLE dbo.OperacionesApp (
    Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_OperacionesApp PRIMARY KEY,
    UsuarioId INT NOT NULL CONSTRAINT FK_OperacionesApp_Usuarios REFERENCES dbo.Usuarios(Id),
    Ruta NVARCHAR(200) NOT NULL,
    Recibida DATETIME2(0) NOT NULL CONSTRAINT DF_OperacionesApp_Recibida DEFAULT SYSDATETIME(),
    CodigoHttp INT NULL,
    Respuesta NVARCHAR(MAX) NULL
);

CREATE INDEX IX_OperacionesApp_Recibida ON dbo.OperacionesApp(Recibida);
GO

-- ============================================================================
-- 8. DATOS DE PRUEBA (todos inventados)
-- ============================================================================
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @hoy DATE = CAST(GETDATE() AS DATE);

INSERT INTO dbo.Roles (Nombre, Descripcion) VALUES
(N'Administrador', N'Acceso total al sistema, configuración y usuarios'),
(N'Encargado de personal', N'Gestión de personal y control de asistencias'),
(N'Encargado de pañol', N'Gestión de herramientas, entregas y devoluciones'),
(N'Responsable de materiales', N'Gestión de inventario, ingresos, salidas y ajustes de materiales'),
(N'Responsable de viandas', N'Control diario de viandas y cierres de jornada'),
(N'Supervisor', N'Consulta de obras, dashboard y reportes generales');

-- Contraseña inicial de todos: Admin123! (se reemplaza por un hash real en el primer ingreso)
INSERT INTO dbo.Usuarios (NombreCompleto, NombreUsuario, Email, PasswordHash, RolId, Activo) VALUES
(N'Carlos Méndez', 'admin', 'admin@example.com', '$2a$11$KIXQ4/8v4H2E7Q7L8X9Z2eJ1k9W8Y7X6V5U4T3S2R1Q0P9O8N7M6', 1, 1),
(N'Laura Ficticia', 'personal', 'personal@example.com', '$2a$11$KIXQ4/8v4H2E7Q7L8X9Z2eJ1k9W8Y7X6V5U4T3S2R1Q0P9O8N7M6', 2, 1),
(N'Roberto Díaz', 'panol', 'panol@example.com', '$2a$11$KIXQ4/8v4H2E7Q7L8X9Z2eJ1k9W8Y7X6V5U4T3S2R1Q0P9O8N7M6', 3, 1),
(N'Mariana Silva', 'materiales', 'materiales@example.com', '$2a$11$KIXQ4/8v4H2E7Q7L8X9Z2eJ1k9W8Y7X6V5U4T3S2R1Q0P9O8N7M6', 4, 1),
(N'Diego Torres', 'viandas', 'viandas@example.com', '$2a$11$KIXQ4/8v4H2E7Q7L8X9Z2eJ1k9W8Y7X6V5U4T3S2R1Q0P9O8N7M6', 5, 1),
(N'Sofía Castro', 'supervisor', 'supervisor@example.com', '$2a$11$KIXQ4/8v4H2E7Q7L8X9Z2eJ1k9W8Y7X6V5U4T3S2R1Q0P9O8N7M6', 6, 1);

INSERT INTO dbo.Trabajadores (Nombre, Apellido, DNI, Legajo, Sector, Puesto, FechaIngreso, Estado, Observaciones, CUIL, FechaNacimiento) VALUES
(N'Juan', N'Pruebas', '99000001', 'LEG-001', N'Plomería', N'Oficial plomero', '20220315', 'Activo', N'Especialista en redes de agua potable', '20-99000001-9', '19850412'),
(N'Miguel', N'Ejemplo', '99000002', 'LEG-002', N'Construcción', N'Oficial albañil', '20210801', 'Activo', N'Capataz de cuadrilla', '20-99000002-7', '19790923'),
(N'Lucas', N'Ficticio', '99000003', 'LEG-003', N'Mantenimiento', N'Ayudante general', '20230110', 'Activo', NULL, '20-99000003-5', '19991105'),
(N'Martín', N'Muestra', '99000004', 'LEG-004', N'Infraestructura', N'Operador de maquinaria', '20200520', 'Activo', N'Carnet habilitante vigente', '20-99000004-3', '19820130'),
(N'Héctor', N'Modelo', '99000005', 'LEG-005', N'Plomería', N'Medio oficial plomero', '20230612', 'Activo', NULL, '20-99000005-1', '19900718'),
(N'Carla', N'Demostración', '99000006', 'LEG-006', N'Obra', N'Obrero', '20240205', 'Activo', NULL, '27-99000006-4', '19960314'),
(N'Pablo', N'Simulado', '99000007', 'LEG-007', N'Obra', N'Obrero', '20240401', 'Activo', NULL, '20-99000007-8', '20010822'),
(N'Sergio', N'Genérico', '99000008', 'LEG-008', N'Obra', N'Obrero', '20240916', 'Activo', NULL, '20-99000008-6', '19881201'),
(N'Andrea', N'Inventada', '99000009', 'LEG-009', N'Electricidad', N'Técnica electricista', '20250303', 'Activo', NULL, '27-99000009-9', '19930627'),
(N'Diego', N'Plantilla', '99000010', 'LEG-010', N'Obra', N'Obrero', '20250714', 'Activo', NULL, '20-99000010-8', '20030209'),
(N'Ramiro', N'Ensayo', '99000011', 'LEG-011', N'Construcción', N'Ayudante albañil', '20231002', 'Licencia', N'Licencia por estudios', '20-99000011-6', '19970510'),
(N'Esteban', N'Borrador', '99000012', 'LEG-012', N'Electricidad', N'Técnico electricista', '20221101', 'Inactivo', N'Baja voluntaria registrada', '20-99000012-4', '19840826');

UPDATE dbo.Trabajadores SET FechaBaja = DATEADD(DAY, -60, @hoy), MotivoBaja = N'Renuncia voluntaria' WHERE Legajo = 'LEG-012';

INSERT INTO dbo.Obras (CodigoObra, Nombre, Descripcion, Direccion, FechaInicio, FechaFinalizacion, Responsable, Estado) VALUES
('OBR-2026-01', N'Red Cloacal Barrio Norte', N'Tendido de cañerías troncales y conexiones domiciliarias', N'Calle Ficticia 100', '20260201', NULL, N'Ing. Marcelo Ruiz', 'Activa'),
('OBR-2026-02', N'Refacción Escuela de Ejemplo', N'Mantenimiento sanitario, tanques y mampostería', N'Calle Ficticia 200', '20260415', NULL, N'Arq. Valeria Paz', 'Activa'),
('OBR-2025-09', N'Pavimentación Acceso Sur', N'Obra de hormigón y desagües pluviales', N'Ruta de Ejemplo Km 4', '20250901', '20260120', N'Ing. Marcelo Ruiz', 'Finalizada');

INSERT INTO dbo.CategoriasHerramientas (Nombre, Descripcion) VALUES
(N'Herramientas Manuales', N'Martillos, pinzas, llaves, destornilladores'),
(N'Herramientas Eléctricas', N'Taladros, amoladoras, sierras circulares'),
(N'Herramientas de Plomería', N'Termofusoras, llaves Stillson, cortacaños'),
(N'Equipos de Medición', N'Niveles láser, cintas métricas, calibres');

-- Disponibles = total - unidades prestadas - unidades devueltas dañadas
INSERT INTO dbo.Herramientas (Codigo, Nombre, Descripcion, CategoriaId, CantidadTotal, CantidadDisponible, Estado) VALUES
('HER-001', N'Martillo Galponero 20oz', N'Mango de fibra de vidrio', 1, 10, 8, 'Operativa'),
('HER-002', N'Taladro Percutor 850W', N'Mandril de 13mm', 2, 6, 5, 'Operativa'),
('HER-003', N'Amoladora Angular 4 1/2"', N'900W con guarda de seguridad', 2, 5, 4, 'Operativa'),
('HER-004', N'Termofusora 800W', N'Boquillas de 20, 25, 32 y 40mm', 3, 4, 3, 'Operativa'),
('HER-005', N'Llave Stillson 14"', N'Para caños de hierro y PVC', 3, 8, 7, 'Operativa'),
('HER-006', N'Nivel Láser Autonivelante', N'Alcance 30 metros con trípode', 4, 2, 2, 'Operativa');

INSERT INTO dbo.EntregasHerramientas (HerramientaId, TrabajadorId, ObraId, Cantidad, CantidadDevuelta, FechaHoraEntrega, UsuarioResponsableId, EstadoInicial, EstadoEntrega, Observaciones) VALUES
(1, 2, 1, 2, 0, DATEADD(HOUR, 8, CAST(DATEADD(DAY, -1, @hoy) AS DATETIME2)), 3, N'Buen estado', 'Pendiente', N'Armado de encofrado'),
(2, 1, 2, 1, 0, DATEADD(HOUR, 8, CAST(DATEADD(DAY, -0, @hoy) AS DATETIME2)), 3, N'Buen estado', 'Pendiente', N'Fijación de soportes'),
(3, 4, 1, 2, 1, DATEADD(HOUR, 8, CAST(DATEADD(DAY, -5, @hoy) AS DATETIME2)), 3, N'Buen estado', 'DevueltaParcial', N'Corte de hierros'),
(5, 5, 2, 2, 2, DATEADD(HOUR, 8, CAST(DATEADD(DAY, -7, @hoy) AS DATETIME2)), 3, N'Buen estado', 'Danada', NULL),
(4, 1, 2, 1, 0, DATEADD(HOUR, 8, CAST(DATEADD(DAY, -10, @hoy) AS DATETIME2)), 3, N'Buen estado', 'Pendiente', N'Instalación de cañería');

INSERT INTO dbo.DevolucionesHerramientas (EntregaHerramientaId, FechaHoraDevolucion, CantidadDevuelta, EstadoDevolucion, UsuarioResponsableId, Observaciones) VALUES
(3, DATEADD(HOUR, 16, CAST(DATEADD(DAY, -3, @hoy) AS DATETIME2)), 1, 'BuenEstado', 3, NULL),
(4, DATEADD(HOUR, 16, CAST(DATEADD(DAY, -6, @hoy) AS DATETIME2)), 1, 'BuenEstado', 3, NULL),
(4, DATEADD(HOUR, 16, CAST(DATEADD(DAY, -6, @hoy) AS DATETIME2)), 1, 'Danada', 3, N'Mordaza rota');

INSERT INTO dbo.CategoriasMateriales (Nombre, Descripcion) VALUES
(N'Construcción', N'Áridos, cemento, ladrillos, hierros y mallas'),
(N'Plomería', N'Caños, codos, válvulas, llaves de paso y selladores'),
(N'Instalaciones', N'Accesorios de gas, agua y desagües'),
(N'Ferretería', N'Tornillos, bulones, discos de corte y fijaciones'),
(N'Materiales eléctricos', N'Cables, caños corrugados, térmicas y cajas'),
(N'Otros', N'Insumos varios de obra y seguridad');

INSERT INTO dbo.UnidadesMedida (Nombre, Abreviatura, PermiteDecimales) VALUES
(N'Unidad', N'u', 0), (N'Metro', N'm', 1), (N'Kilogramo', N'kg', 1), (N'Litro', N'L', 1), (N'Bolsa', N'bolsa', 0),
(N'Caja', N'caja', 0), (N'Paquete', N'paq', 0), (N'Metro cuadrado', N'm2', 1), (N'Metro cúbico', N'm3', 1);

INSERT INTO dbo.Proveedores (RazonSocial) VALUES
(N'Corralón de Ejemplo S.R.L.'), (N'Sanitarios de Prueba');

INSERT INTO dbo.Materiales (Codigo, Nombre, Descripcion, CategoriaId, UnidadMedidaId, StockActual, StockMinimo, Estado) VALUES
('MAT-001', N'Cemento Portland x 50kg', N'Uso general', 1, 5, 120, 40, 'Activo'),
('MAT-002', N'Arena Fina', N'Arena lavada para revoque', 1, 9, 18.5, 10, 'Activo'),
('MAT-003', N'Piedra Partida 6-20', N'Para hormigón', 1, 9, 8, 10, 'Activo'),
('MAT-004', N'Ladrillo Hueco 12x18x33', N'Cerámico portante', 1, 1, 1500, 500, 'Activo'),
('MAT-005', N'Hierro Nervado 10mm x 12m', N'Acero ADN 420', 1, 1, 85, 30, 'Activo'),
('MAT-006', N'Caño Termofusión 25mm x 4m', N'PN20 agua fría y caliente', 2, 2, 64, 40, 'Activo'),
('MAT-007', N'Codo 90° Termofusión 25mm', N'Polipropileno', 2, 1, 15, 25, 'Activo'),
('MAT-008', N'Llave de Paso Esférica 3/4"', N'Bronce cromado', 2, 1, 12, 10, 'Activo'),
('MAT-009', N'Sellador Silicona Neutra', N'Cartucho 280ml', 2, 1, 22, 15, 'Activo');

INSERT INTO dbo.MovimientosMateriales (MaterialId, TipoMovimiento, Cantidad, UnidadMedidaId, StockAnterior, StockResultante, FechaHora, UsuarioResponsableId, TrabajadorId, ObraId, Proveedor, NumeroRemito, Observaciones) VALUES
(1, 'Ingreso', 150, 5, 0, 150, DATEADD(HOUR, 9, CAST(DATEADD(DAY, -12, @hoy) AS DATETIME2)), 4, NULL, NULL, N'Corralón de Ejemplo S.R.L.', N'REM-DEMO-001', N'Compra mensual'),
(6, 'Ingreso', 80, 2, 0, 80, DATEADD(HOUR, 9, CAST(DATEADD(DAY, -11, @hoy) AS DATETIME2)), 4, NULL, NULL, N'Sanitarios de Prueba', N'REM-DEMO-002', N'Reposición de cañerías'),
(7, 'Ingreso', 40, 1, 0, 40, DATEADD(HOUR, 10, CAST(DATEADD(DAY, -11, @hoy) AS DATETIME2)), 4, NULL, NULL, N'Sanitarios de Prueba', N'REM-DEMO-002', NULL),
(1, 'Salida', 30, 5, 150, 120, DATEADD(HOUR, 10, CAST(DATEADD(DAY, -4, @hoy) AS DATETIME2)), 4, 2, 1, NULL, NULL, N'Retiro para bases'),
(6, 'Salida', 16, 2, 80, 64, DATEADD(HOUR, 11, CAST(DATEADD(DAY, -2, @hoy) AS DATETIME2)), 4, 1, 2, NULL, NULL, N'Consumo en baños'),
(7, 'Salida', 25, 1, 40, 15, DATEADD(HOUR, 11, CAST(DATEADD(DAY, -1, @hoy) AS DATETIME2)), 4, 5, 2, NULL, NULL, NULL);

INSERT INTO dbo.Asistencias (TrabajadorId, Fecha, HoraEntrada, HoraSalida, Estado, UsuarioResponsableId, Observaciones) VALUES
(1, DATEADD(DAY, -2, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(2, DATEADD(DAY, -2, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(3, DATEADD(DAY, -2, @hoy), '07:40', '16:00', 'Tardanza', 2, N'Demora de transporte'),
(4, DATEADD(DAY, -2, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(5, DATEADD(DAY, -2, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(6, DATEADD(DAY, -2, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(7, DATEADD(DAY, -2, @hoy), NULL, NULL, 'Ausente', 2, NULL),
(8, DATEADD(DAY, -2, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(9, DATEADD(DAY, -2, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(10, DATEADD(DAY, -2, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(1, DATEADD(DAY, -1, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(2, DATEADD(DAY, -1, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(3, DATEADD(DAY, -1, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(4, DATEADD(DAY, -1, @hoy), NULL, NULL, 'Justificado', 2, N'Presentó certificado'),
(5, DATEADD(DAY, -1, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(6, DATEADD(DAY, -1, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(7, DATEADD(DAY, -1, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(8, DATEADD(DAY, -1, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(9, DATEADD(DAY, -1, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(10, DATEADD(DAY, -1, @hoy), '07:00', '16:00', 'Presente', 2, NULL),
(1, @hoy, '07:00', NULL, 'Presente', 2, N'Ingreso puntual'),
(2, @hoy, '07:05', NULL, 'Presente', 2, NULL),
(3, @hoy, '07:35', NULL, 'Tardanza', 2, NULL),
(4, @hoy, NULL, NULL, 'Ausente', 2, N'Avisó que no asiste'),
(5, @hoy, '07:00', NULL, 'Presente', 2, NULL),
(6, @hoy, '06:55', NULL, 'Presente', 2, NULL),
(7, @hoy, '07:00', NULL, 'Presente', 2, NULL),
(8, @hoy, '07:02', NULL, 'Presente', 2, NULL);

INSERT INTO dbo.ViandasJornada (Fecha, Turno, ViandasRecibidas, ViandasEntregadas, ViandasSobrantes, ViandasFaltantes, Cerrada, FechaCierre, UsuarioCierreId, Observaciones) VALUES
(DATEADD(DAY, -1, @hoy), 'Almuerzo', 10, 9, 1, 0, 1, DATEADD(HOUR, 14, CAST(DATEADD(DAY, -1, @hoy) AS DATETIME2)), 5, N'Día cerrado de ejemplo'),
(@hoy, 'Almuerzo', 10, 4, 6, 0, 0, NULL, NULL, N'Entrega en curso');

INSERT INTO dbo.EntregasViandas (JornadaId, TrabajadorId, Fecha, Turno, Estado, HoraEntrega, UsuarioResponsableId, Observaciones) VALUES
(1, 1, DATEADD(DAY, -1, @hoy), 'Almuerzo', 'Entregada', '12:11', 5, NULL),
(1, 2, DATEADD(DAY, -1, @hoy), 'Almuerzo', 'Entregada', '12:12', 5, NULL),
(1, 3, DATEADD(DAY, -1, @hoy), 'Almuerzo', 'Entregada', '12:13', 5, NULL),
(1, 4, DATEADD(DAY, -1, @hoy), 'Almuerzo', 'NoCorresponde', NULL, 5, N'No asistió'),
(1, 5, DATEADD(DAY, -1, @hoy), 'Almuerzo', 'Entregada', '12:15', 5, NULL),
(1, 6, DATEADD(DAY, -1, @hoy), 'Almuerzo', 'Entregada', '12:16', 5, NULL),
(1, 7, DATEADD(DAY, -1, @hoy), 'Almuerzo', 'Entregada', '12:17', 5, NULL),
(1, 8, DATEADD(DAY, -1, @hoy), 'Almuerzo', 'Entregada', '12:18', 5, NULL),
(1, 9, DATEADD(DAY, -1, @hoy), 'Almuerzo', 'Entregada', '12:19', 5, NULL),
(1, 10, DATEADD(DAY, -1, @hoy), 'Almuerzo', 'Entregada', '12:20', 5, NULL),
(2, 1, @hoy, 'Almuerzo', 'Entregada', '12:11', 5, NULL),
(2, 2, @hoy, 'Almuerzo', 'Entregada', '12:12', 5, NULL),
(2, 3, @hoy, 'Almuerzo', 'Pendiente', NULL, 5, NULL),
(2, 4, @hoy, 'Almuerzo', 'NoCorresponde', NULL, 5, N'Ausente en la jornada'),
(2, 5, @hoy, 'Almuerzo', 'Entregada', '12:15', 5, NULL),
(2, 6, @hoy, 'Almuerzo', 'Entregada', '12:16', 5, NULL),
(2, 7, @hoy, 'Almuerzo', 'Pendiente', NULL, 5, NULL),
(2, 8, @hoy, 'Almuerzo', 'Incidencia', NULL, 5, N'La vianda llegó dañada'),
(2, 9, @hoy, 'Almuerzo', 'Pendiente', NULL, 5, NULL),
(2, 10, @hoy, 'Almuerzo', 'Pendiente', NULL, 5, NULL);

INSERT INTO dbo.Auditoria (FechaHora, UsuarioId, Modulo, Accion, Entidad, EntidadId, Detalle) VALUES
(DATEADD(HOUR, 14, CAST(DATEADD(DAY, -1, @hoy) AS DATETIME2)), 5, N'Viandas', N'Cierre', N'ViandasJornada', 1, N'Cierre de ejemplo del almuerzo');

COMMIT TRANSACTION;
GO

SELECT (SELECT COUNT(*) FROM dbo.Trabajadores) AS Trabajadores,
       (SELECT COUNT(*) FROM dbo.Usuarios) AS Usuarios;
GO

SET NOEXEC OFF;
GO
