-- ============================================================================
-- REVISAR ANTES DE PUBLICAR EN INTERNET
-- No cambia nada: solo muestra lo que hay que arreglar antes de que la dirección
-- del hosting sea accesible. Ejecutarlo sobre la base elegida en la lista de
-- bases de SSMS: antes de descargar la copia (en la PC) y después de restaurarla
-- (en el hosting).
-- ============================================================================
SET NOCOUNT ON;
IF OBJECT_ID(N'dbo.Usuarios', N'U') IS NULL
BEGIN
    RAISERROR(N'Elegí la base de la aplicación en la lista de bases de SSMS.', 16, 1);
    SET NOEXEC ON;
END
GO

-- 1. Usuarios activos que todavía tienen la contraseña inicial Admin123!
--    El primero que entre con ella elige la contraseña nueva y se queda con la cuenta.
--    Cambiales la contraseña (Usuarios > editar) o desactivalos. Tiene que salir vacío.
SELECT NombreUsuario, NombreCompleto, 'Tiene la contraseña inicial Admin123!' AS Problema
FROM dbo.Usuarios
WHERE Activo = 1
  AND PasswordHash = '$2a$11$KIXQ4/8v4H2E7Q7L8X9Z2eJ1k9W8Y7X6V5U4T3S2R1Q0P9O8N7M6';

-- 2. Tablas de la aplicación (tienen que ser 18, con OperacionesApp)
SELECT COUNT(*) AS TablasDeLaAplicacion,
       CASE WHEN OBJECT_ID(N'dbo.OperacionesApp', N'U') IS NULL
            THEN 'Falta OperacionesApp: ejecutar ActualizarBase-AppSinSenal.sql' ELSE 'OK' END AS AppSinSenal
FROM sys.tables WHERE is_ms_shipped = 0;

-- 3. Cantidad de datos (para comparar la PC con el hosting después de restaurar)
SELECT (SELECT COUNT(*) FROM dbo.Usuarios) AS Usuarios,
       (SELECT COUNT(*) FROM dbo.Trabajadores) AS Trabajadores,
       (SELECT COUNT(*) FROM dbo.Asistencias) AS Asistencias,
       (SELECT COUNT(*) FROM dbo.EntregasViandas) AS Viandas,
       (SELECT COUNT(*) FROM dbo.EntregasHerramientas) AS EntregasPanol;
GO
SET NOEXEC OFF;
GO
