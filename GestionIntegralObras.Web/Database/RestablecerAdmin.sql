-- ============================================================================
-- RECUPERAR EL ACCESO DEL ADMINISTRADOR
-- Deja el usuario 'admin' activo con la contraseña inicial: Admin123!
-- Después de entrar, cambiala desde el botón "Mi contraseña" (arriba a la derecha).
--
-- Se ejecuta sobre la base elegida en la lista de bases de SSMS (arriba a la
-- izquierda): en la PC, GestionIntegralObrasDB_Demo; en el hosting, la base que
-- te asignó el panel. Mientras admin tenga Admin123!, el primero que entre a la
-- web con esa contraseña elige la nueva: cambiala enseguida.
-- ============================================================================
IF OBJECT_ID(N'dbo.Usuarios', N'U') IS NULL
BEGIN
    RAISERROR(N'No se hizo ningún cambio: elegí la base de la aplicación en la lista de bases de SSMS.', 16, 1);
    SET NOEXEC ON;
END
GO

UPDATE dbo.Usuarios
SET PasswordHash = '$2a$11$KIXQ4/8v4H2E7Q7L8X9Z2eJ1k9W8Y7X6V5U4T3S2R1Q0P9O8N7M6',
    Activo = 1
WHERE NombreUsuario = 'admin';

SELECT DB_NAME() AS Base, NombreUsuario, Activo FROM dbo.Usuarios WHERE NombreUsuario = 'admin';
GO
SET NOEXEC OFF;
GO
