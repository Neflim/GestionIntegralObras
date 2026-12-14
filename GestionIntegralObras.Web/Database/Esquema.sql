-- Estructura de la base de datos (sin datos). La usa la aplicación para armar las copias de seguridad.
-- Si se agrega o cambia una tabla, hay que actualizar también este archivo.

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
