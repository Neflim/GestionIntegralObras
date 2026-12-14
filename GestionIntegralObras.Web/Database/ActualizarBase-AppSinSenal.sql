-- ============================================================================
-- ACTUALIZACIÓN: app del celular sin señal (etapa 5)
-- Agrega la tabla OperacionesApp. Sirve para que, si el celular manda dos veces
-- lo mismo (porque se cortó la señal justo cuando la web contestaba), la web lo
-- reconozca y no lo cargue dos veces (por ejemplo, una entrega de pañol).
--
-- * No cambia ni borra nada de lo que ya existe.
-- * Se puede ejecutar más de una vez: si la tabla ya está, no hace nada.
-- * Guarda solo el código de cada envío, quién lo mandó, cuándo y la respuesta
--   corta de la web (por ejemplo "Entrega registrada"). Nada de DNI ni CUIL.
--   Lo de más de 30 días se borra solo.
--
-- ANTES DE EJECUTAR: si tu base no se llama GestionIntegralObrasDB_Demo,
-- cambiá el nombre en la línea USE de abajo.
-- ============================================================================
USE [GestionIntegralObrasDB_Demo];
GO

IF OBJECT_ID(N'dbo.OperacionesApp', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OperacionesApp (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_OperacionesApp PRIMARY KEY,  -- lo genera el celular
        UsuarioId INT NOT NULL CONSTRAINT FK_OperacionesApp_Usuarios REFERENCES dbo.Usuarios(Id),
        Ruta NVARCHAR(200) NOT NULL,                                             -- qué se pidió, por ejemplo /api/panol/entregas
        Recibida DATETIME2(0) NOT NULL CONSTRAINT DF_OperacionesApp_Recibida DEFAULT SYSDATETIME(),
        CodigoHttp INT NULL,                                                     -- NULL mientras se está procesando
        Respuesta NVARCHAR(MAX) NULL                                             -- lo que contestó la web, para repetirlo igual
    );
    CREATE INDEX IX_OperacionesApp_Recibida ON dbo.OperacionesApp(Recibida);
    PRINT 'Tabla OperacionesApp creada.';
END
ELSE
    PRINT 'La tabla OperacionesApp ya existía: no se cambió nada.';
GO

SELECT COUNT(*) AS OperacionesGuardadas FROM dbo.OperacionesApp;
GO
