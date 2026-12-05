document.addEventListener("DOMContentLoaded", function () {
    const toggleBtn = document.getElementById("sidebarToggle");
    const sidebar = document.getElementById("sidebarMenu");
    if (toggleBtn && sidebar) {
        toggleBtn.addEventListener("click", function () {
            sidebar.classList.toggle("show");
        });
    }

    // Formularios que piden confirmación o un motivo antes de enviarse
    document.querySelectorAll("form[data-confirmar]").forEach(function (form) {
        form.addEventListener("submit", function (e) {
            if (!window.confirm(form.dataset.confirmar)) e.preventDefault();
        });
    });

    document.querySelectorAll("form[data-pedir-motivo]").forEach(function (form) {
        form.addEventListener("submit", function (e) {
            const motivo = (window.prompt(form.dataset.pedirMotivo) || "").trim();
            if (!motivo) {
                e.preventDefault();
                return;
            }
            form.querySelector("input[name='motivoBaja']").value = motivo;
        });
    });

    document.querySelectorAll("[data-enviar-al-cambiar]").forEach(function (campo) {
        campo.addEventListener("change", function () {
            // Al escribir el año a mano el navegador avisa con fechas incompletas (año 0002, 0020...)
            if (!campo.value || (campo.type === "date" && campo.value < "2000")) return;
            campo.form.submit();
        });
    });

    // Búsqueda y filtros rápidos dentro de una tabla (se recuerdan al recargar la página)
    const sinAcentos = function (texto) {
        return (texto || "").normalize("NFD").replace(/[̀-ͯ]/g, "").toLowerCase();
    };
    const guardar = function (clave, valor) {
        try { sessionStorage.setItem(clave, valor); } catch (e) { /* almacenamiento no disponible */ }
    };
    const leer = function (clave) {
        try { return sessionStorage.getItem(clave) || ""; } catch (e) { return ""; }
    };

    document.querySelectorAll("table[id]").forEach(function (tabla) {
        const selector = "#" + tabla.id;
        const buscador = document.querySelector("[data-buscar='" + selector + "']");
        const grupo = document.querySelector("[data-filtros='" + selector + "']");
        if (!buscador && !grupo) return;

        const clave = location.pathname + selector;
        let estado = grupo ? leer(clave + ":estado") : "";

        const aplicar = function () {
            const texto = buscador ? sinAcentos(buscador.value.trim()) : "";
            tabla.querySelectorAll("tbody tr").forEach(function (fila) {
                const coincideTexto = !texto || sinAcentos(fila.dataset.texto || fila.textContent).includes(texto);
                const coincideEstado = !estado || fila.dataset.estado === estado;
                fila.hidden = !(coincideTexto && coincideEstado);
            });
        };

        if (buscador) {
            buscador.value = leer(clave + ":texto");
            buscador.addEventListener("input", function () {
                guardar(clave + ":texto", buscador.value);
                aplicar();
            });
        }

        if (grupo) {
            const botones = grupo.querySelectorAll("[data-filtro]");
            const marcar = function () {
                botones.forEach(function (b) { b.classList.toggle("active", b.dataset.filtro === estado); });
            };
            botones.forEach(function (boton) {
                boton.addEventListener("click", function () {
                    estado = boton.dataset.filtro;
                    guardar(clave + ":estado", estado);
                    marcar();
                    aplicar();
                });
            });
            marcar();
        }

        aplicar();
    });

    // Al guardar un cambio se vuelve a la misma fila (después de aplicar los filtros)
    const destino = location.hash ? document.getElementById(location.hash.slice(1)) : null;
    if (destino && !destino.hidden) destino.scrollIntoView({ block: "center" });

    // Reportes: mostrar solo los filtros que corresponden al tipo elegido
    const tipo = document.querySelector("[data-tipo-reporte]");
    if (tipo) {
        const ajustar = function () {
            document.querySelectorAll("[data-solo-para]").forEach(function (bloque) {
                bloque.hidden = !bloque.dataset.soloPara.split(",").includes(tipo.value);
            });
        };
        tipo.addEventListener("change", ajustar);
        ajustar();
    }

    // Aviso al descargar un archivo: la descarga no cambia de página y puede pasar inadvertida
    document.querySelectorAll("[data-descarga]").forEach(function (boton) {
        boton.addEventListener("click", function () {
            let aviso = document.getElementById("avisoDescarga");
            if (!aviso) {
                aviso = document.createElement("div");
                aviso.id = "avisoDescarga";
                aviso.className = "alert alert-info shadow aviso-descarga";
                aviso.setAttribute("role", "status");
                document.body.appendChild(aviso);
            }
            aviso.textContent = "Generando el archivo… Cuando termine vas a encontrarlo en la carpeta Descargas (Ctrl + J en el navegador).";
            aviso.hidden = false;
            clearTimeout(aviso.temporizador);
            aviso.temporizador = setTimeout(function () { aviso.hidden = true; }, 8000);
        });
    });
});
