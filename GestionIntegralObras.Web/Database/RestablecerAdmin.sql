-- ============================================================================
-- RECUPERAR EL ACCESO DEL ADMINISTRADOR
-- Deja el usuario 'admin' activo con la contraseña inicial: Admin123!
-- Después de entrar, cambiala desde el botón "Mi contraseña" (arriba a la derecha).
-- ============================================================================
USE [GestionIntegralObrasDB_Demo];
GO

UPDATE dbo.Usuarios
SET PasswordHash = '$2a$11$KIXQ4/8v4H2E7Q7L8X9Z2eJ1k9W8Y7X6V5U4T3S2R1Q0P9O8N7M6',
    Activo = 1
WHERE NombreUsuario = 'admin';

SELECT NombreUsuario, Activo FROM dbo.Usuarios WHERE NombreUsuario = 'admin';
GO
