#!/usr/bin/env python3
"""Prueba de punta a punta la API del celular contra una base demo recién creada.

Uso: probar_api.py [direccion]   (por defecto http://127.0.0.1:5280)

OJO: solo para la base demo (BaseDeDatosDemo.sql) recién creada. Cambia la contraseña
inicial de los usuarios de prueba y carga viandas, asistencia y entregas de pañol.
Nunca correrla contra una base con datos reales.
"""

import datetime
import json
import sys
import uuid
import urllib.error
import urllib.request

BASE = (sys.argv[1] if len(sys.argv) > 1 else "http://127.0.0.1:5280").rstrip("/")
INICIAL = "Admin123!"
NUEVA = "Prueba-Api-2026"
HOY = datetime.date.today()

fallas = []
ULTIMOS_ENCABEZADOS = {}


def pedir(metodo, ruta, cuerpo=None, token=None, encabezados=None):
    datos = None if cuerpo is None else json.dumps(cuerpo).encode()
    pedido = urllib.request.Request(BASE + ruta, data=datos, method=metodo)
    pedido.add_header("Accept", "application/json")
    if datos is not None:
        pedido.add_header("Content-Type", "application/json")
    if token:
        pedido.add_header("Authorization", "Bearer " + token)
    for clave, valor in (encabezados or {}).items():
        pedido.add_header(clave, valor)
    global ULTIMOS_ENCABEZADOS
    try:
        with urllib.request.urlopen(pedido, timeout=30) as r:
            texto = r.read().decode()
            codigo = r.status
            ULTIMOS_ENCABEZADOS = dict(r.headers)
    except urllib.error.HTTPError as e:
        texto = e.read().decode()
        codigo = e.code
        ULTIMOS_ENCABEZADOS = dict(e.headers)
    try:
        js = json.loads(texto) if texto else None
    except json.JSONDecodeError:
        js = {"_texto": texto[:200]}
    revisar_datos_personales(ruta, js)
    return codigo, js


def revisar_datos_personales(ruta, js):
    """Ninguna respuesta puede traer DNI, CUIL ni fecha de nacimiento."""
    prohibidas = {"dni", "cuil", "fechanacimiento"}

    def recorrer(x):
        if isinstance(x, dict):
            for k, v in x.items():
                if k.lower() in prohibidas:
                    fallas.append(f"{ruta}: la respuesta trae el campo {k}")
                recorrer(v)
        elif isinstance(x, list):
            for v in x:
                recorrer(v)

    recorrer(js)


def esperar(nombre, condicion, detalle=""):
    if condicion:
        print("OK   ", nombre)
    else:
        print("FALLA", nombre, detalle)
        fallas.append(nombre)


def ingresar(usuario, clave):
    return pedir("POST", "/api/sesion/ingresar", {"usuario": usuario, "clave": clave})


def ingresar_y_cambiar(usuario):
    """Ingresa con la contraseña inicial y la cambia, como haría la app la primera vez."""
    c, js = ingresar(usuario, INICIAL)
    esperar(f"{usuario}: ingresa con la contraseña inicial", c == 200 and js["usuario"]["debeCambiarClave"], f"{c} {js}")
    c, js = pedir("POST", "/api/sesion/cambiar-clave", {"claveActual": INICIAL, "claveNueva": NUEVA}, js["token"])
    esperar(f"{usuario}: cambia la contraseña", c == 200 and not js["usuario"]["debeCambiarClave"], f"{c} {js}")
    return js["token"]


# ---------------- Sesión ----------------

c, js = pedir("GET", "/api/estado")
esperar("estado sin ingresar: es esta web", c == 200 and js["app"] == "Gestión Obras" and js["versionApi"] >= 1, f"{c} {js}")

c, js = pedir("GET", "/api/viandas")
esperar("sin token: 401", c == 401, c)

c, js = pedir("POST", "/api/sesion/ingresar", {"usuario": "", "clave": ""})
esperar("ingresar vacío: 400 con mensaje", c == 400 and js.get("codigo") == "datos_invalidos" and js.get("error"), f"{c} {js}")

c, js = ingresar("admin", "mal")
esperar("contraseña incorrecta: 401", c == 401 and js.get("codigo") == "clave_incorrecta", f"{c} {js}")

c, js = ingresar("admin", INICIAL)
esperar("admin entra y debe cambiar la contraseña", c == 200 and js["usuario"]["debeCambiarClave"] and js["tokenTipo"] == "Bearer", f"{c} {js}")
token_inicial = js["token"]
esperar("admin tiene todos los permisos", all(js["usuario"]["permisos"].values()), js["usuario"]["permisos"])

c, js = pedir("GET", "/api/viandas", token=token_inicial)
esperar("con contraseña inicial no deja usar viandas (403)", c == 403 and js.get("codigo") == "debe_cambiar_clave", f"{c} {js}")

c, js = pedir("GET", "/api/sesion/yo", token=token_inicial)
esperar("con contraseña inicial sí deja ver quién es", c == 200 and js["rol"] == "Administrador", f"{c} {js}")

c, js = pedir("POST", "/api/sesion/cambiar-clave", {"claveActual": INICIAL, "claveNueva": "corta"}, token_inicial)
esperar("contraseña nueva corta: 400", c == 400, f"{c} {js}")

c, js = pedir("POST", "/api/sesion/cambiar-clave", {"claveActual": INICIAL, "claveNueva": "admin123!"}, token_inicial)
esperar("no acepta volver a la contraseña inicial", c == 400, f"{c} {js}")

c, js = pedir("POST", "/api/sesion/cambiar-clave", {"claveActual": INICIAL, "claveNueva": NUEVA}, token_inicial)
esperar("admin cambia la contraseña", c == 200 and not js["usuario"]["debeCambiarClave"], f"{c} {js}")
admin = js["token"]
renovar_admin = js["tokenRenovar"]

c, js = pedir("GET", "/api/sesion/yo", token=token_inicial)
esperar("el token anterior deja de valer al cambiar la contraseña", c == 401 and js.get("codigo") == "sesion_vencida", f"{c} {js}")

c, js = pedir("POST", "/api/sesion/renovar", {"tokenRenovar": renovar_admin})
esperar("renovar da un token que funciona", c == 200 and pedir("GET", "/api/sesion/yo", token=js["token"])[0] == 200, f"{c} {js}")

c, js = pedir("POST", "/api/sesion/renovar", {"tokenRenovar": "cualquiera"})
esperar("renovar con basura: 401", c == 401, f"{c} {js}")

c, js = pedir("POST", "/api/sesion/renovar", {"tokenRenovar": admin})
esperar("el token común no sirve para renovar", c == 401, f"{c} {js}")

c, js = pedir("GET", "/api/viandas", token=renovar_admin)
esperar("el token de renovar no sirve para entrar", c == 401, f"{c} {js}")

viandas = ingresar_y_cambiar("viandas")
personal = ingresar_y_cambiar("personal")
panol = ingresar_y_cambiar("panol")
supervisor = ingresar_y_cambiar("supervisor")
materiales = ingresar_y_cambiar("materiales")

# ---------------- Roles ----------------

esperar("viandas no ve asistencia (403)", pedir("GET", "/api/asistencia", token=viandas)[0] == 403)
esperar("viandas no ve pañol (403)", pedir("GET", "/api/panol/entregas", token=viandas)[0] == 403)
esperar("pañol no ve viandas (403)", pedir("GET", "/api/viandas", token=panol)[0] == 403)
esperar("personal no ve pañol (403)", pedir("GET", "/api/panol/entregas", token=personal)[0] == 403)
esperar("materiales no ve nada de esto (403)",
        all(pedir("GET", r, token=materiales)[0] == 403 for r in ("/api/viandas", "/api/asistencia", "/api/panol/entregas")))

c, js = pedir("GET", "/api/viandas", token=supervisor)
esperar("supervisor ve viandas pero no puede editar", c == 200 and js["puedeEditar"] is False, f"{c} {js}")
c, js = pedir("POST", "/api/viandas/iniciar", {"fecha": HOY.isoformat(), "turno": "Cena"}, supervisor)
esperar("supervisor no puede iniciar viandas (403)", c == 403, f"{c} {js}")
c, js = pedir("POST", "/api/asistencia/presentes", {"fecha": HOY.isoformat()}, supervisor)
esperar("supervisor no puede cargar asistencia (403)", c == 403, f"{c} {js}")
c, js = pedir("GET", "/api/panol/opciones", token=supervisor)
esperar("supervisor no puede pedir opciones de entrega (403)", c == 403, f"{c} {js}")

c, js = pedir("GET", "/api/sesion/yo", token=viandas)
p = js["permisos"]
esperar("permisos del responsable de viandas", p["verViandas"] and p["editarViandas"] and not p["verAsistencia"] and not p["verPanol"], js)

# ---------------- Viandas ----------------

c, js = pedir("GET", f"/api/viandas?fecha={HOY.isoformat()}", token=viandas)
esperar("solo el turno Almuerzo (appsettings.json)", c == 200 and js["turnos"] == ["Almuerzo"] and js["turno"] == "Almuerzo", js and js.get("turnos"))
c, js = pedir("GET", f"/api/viandas?fecha={HOY.isoformat()}&turno=Cena", token=viandas)
esperar("un turno que no se usa vuelve a Almuerzo", c == 200 and js["turno"] == "Almuerzo", js and js.get("turno"))

# Un día sin empezar (para atrás desde hoy), con el único turno
turno, DIA_VIANDAS = "Almuerzo", None
for atras in range(0, 60):
    d = HOY - datetime.timedelta(days=atras)
    c, js = pedir("GET", f"/api/viandas?fecha={d.isoformat()}&turno={turno}", token=viandas)
    if c == 200 and js["jornada"] is None:
        DIA_VIANDAS = d
        break
esperar("hay un día sin empezar para probar viandas", DIA_VIANDAS is not None)

if DIA_VIANDAS:
    c, js = pedir("POST", "/api/viandas/iniciar", {"fecha": DIA_VIANDAS.isoformat(), "turno": turno}, viandas)
    esperar("iniciar el control del día", c == 200 and js["jornada"] and len(js["entregas"]) > 0, f"{c} {js}")
    jornada = js["jornada"]["id"]
    entrega = js["entregas"][0]["id"]
    esperar("las viandas traen al trabajador con nombre y legajo",
            js["entregas"][0]["trabajador"]["nombre"] and "legajo" in js["entregas"][0]["trabajador"], js["entregas"][0])

    c, js2 = pedir("POST", "/api/viandas/iniciar", {"fecha": DIA_VIANDAS.isoformat(), "turno": turno}, viandas)
    esperar("iniciar dos veces no duplica", c == 200 and js2["jornada"]["id"] == jornada and len(js2["entregas"]) == len(js["entregas"]), f"{c}")

    esperar("cargar recibidas", pedir("POST", f"/api/viandas/jornadas/{jornada}/recibidas", {"recibidas": 10}, viandas)[0] == 200)
    c, js = pedir("POST", f"/api/viandas/jornadas/{jornada}/recibidas", {"recibidas": -1}, viandas)
    esperar("recibidas negativas: 400", c == 400, f"{c} {js}")

    esperar("marcar una entrega", pedir("POST", f"/api/viandas/entregas/{entrega}", {"estado": "Entregada"}, viandas)[0] == 200)
    # Sin hora del celular queda la hora de Argentina, aunque el servidor esté en otra zona
    # (en GitHub Actions la web y SQL Server corren en UTC)
    c, js = pedir("GET", f"/api/viandas?fecha={DIA_VIANDAS.isoformat()}&turno={turno}", token=viandas)
    hora = next(e for e in js["entregas"] if e["id"] == entrega)["hora"] or "--:--"
    ahora = datetime.datetime.now(datetime.timezone(datetime.timedelta(hours=-3)))
    try:
        diferencia = abs((int(hora[:2]) * 60 + int(hora[3:5])) - (ahora.hour * 60 + ahora.minute)) % 1440
    except ValueError:
        diferencia = 9999
    esperar("la hora de entrega es la de Argentina", min(diferencia, 1440 - diferencia) <= 2, f"guardó {hora}, en Argentina son las {ahora:%H:%M}")
    # Marcada sin señal y enviada más tarde: queda la hora en que se marcó en el celular
    pedir("POST", f"/api/viandas/entregas/{entrega}", {"estado": "Pendiente"}, viandas)
    c, js = pedir("POST", f"/api/viandas/entregas/{entrega}", {"estado": "Entregada", "hora": "12:10"}, viandas)
    c, js = pedir("GET", f"/api/viandas?fecha={DIA_VIANDAS.isoformat()}&turno={turno}", token=viandas)
    esperar("la vianda queda con la hora del celular", next(e for e in js["entregas"] if e["id"] == entrega)["hora"] == "12:10", js and [e for e in js["entregas"] if e["id"] == entrega])
    c, js = pedir("POST", f"/api/viandas/entregas/{entrega}", {"estado": "Incidencia"}, viandas)
    esperar("incidencia sin nota: 400 con el mensaje de la web", c == 400 and "nota" in js["error"], f"{c} {js}")
    c, js = pedir("POST", f"/api/viandas/entregas/{entrega}", {"estado": "Cualquiera"}, viandas)
    esperar("estado inventado: 400", c == 400, f"{c} {js}")

    c, js = pedir("POST", f"/api/viandas/jornadas/{jornada}/marcar-pendientes", {}, viandas)
    esperar("marcar pendientes como entregadas", c == 200 and js["cantidad"] >= 1, f"{c} {js}")

    c, js = pedir("GET", f"/api/viandas?fecha={DIA_VIANDAS.isoformat()}&turno={turno}", token=viandas)
    esperar("totales: ya no quedan pendientes", c == 200 and js["totales"]["pendientes"] == 0, js and js.get("totales"))

    esperar("cerrar el día", pedir("POST", f"/api/viandas/jornadas/{jornada}/cerrar", {}, viandas)[0] == 200)
    c, js = pedir("POST", f"/api/viandas/entregas/{entrega}", {"estado": "NoCorresponde"}, viandas)
    esperar("con el día cerrado no deja cambiar (400)", c == 400 and js.get("error"), f"{c} {js}")

c, js = pedir("GET", "/api/viandas?fecha=13-12-2026", token=viandas)
esperar("fecha mal escrita: 400 con explicación", c == 400 and "fecha" in js["error"].lower(), f"{c} {js}")

# ---------------- Asistencia ----------------

dia, faltan = None, []
for atras in range(0, 30):
    d = HOY - datetime.timedelta(days=atras)
    c, js = pedir("GET", f"/api/asistencia?fecha={d.isoformat()}", token=personal)
    if c == 200 and js["sinCargar"]:
        dia, faltan = d, js["sinCargar"]
        break
esperar("hay un día con trabajadores sin cargar", dia is not None)

if dia:
    esperar("puede editar asistencia", js["puedeEditar"] is True and "Presente" in js["estados"])
    t = faltan[0]["id"]
    c, js = pedir("POST", "/api/asistencia/entradas", {"trabajadorId": t, "fecha": dia.isoformat(), "hora": "08:05", "estado": "Presente"}, personal)
    esperar("registrar una entrada", c == 200, f"{c} {js}")
    c, js = pedir("POST", "/api/asistencia/entradas", {"trabajadorId": t, "fecha": dia.isoformat(), "hora": "08:05", "estado": "Presente"}, personal)
    esperar("la misma entrada dos veces: 400", c == 400 and "Ya existe" in js["error"], f"{c} {js}")
    c, js = pedir("POST", "/api/asistencia/entradas", {"trabajadorId": t, "fecha": (HOY + datetime.timedelta(days=2)).isoformat(), "estado": "Presente"}, personal)
    esperar("fecha futura: 400", c == 400 and "futura" in js["error"], f"{c} {js}")
    c, js = pedir("POST", "/api/asistencia/entradas", {"trabajadorId": t, "fecha": dia.isoformat(), "hora": "25:99", "estado": "Presente"}, personal)
    esperar("hora mal escrita: 400", c == 400 and "hora" in js["error"].lower(), f"{c} {js}")

    c, js = pedir("GET", f"/api/asistencia?fecha={dia.isoformat()}", token=personal)
    registro = next(r for r in js["registros"] if r["trabajador"]["id"] == t)
    esperar("la entrada quedó con la hora del celular", registro["entrada"] == "08:05" and registro["salida"] is None, registro)

    c, js = pedir("POST", f"/api/asistencia/{registro['id']}/salida", {"hora": "07:00"}, personal)
    esperar("salida antes de la entrada: 400", c == 400, f"{c} {js}")
    esperar("registrar la salida", pedir("POST", f"/api/asistencia/{registro['id']}/salida", {"hora": "17:10"}, personal)[0] == 200)
    c, js = pedir("POST", f"/api/asistencia/{registro['id']}/salida", {"hora": "17:20"}, personal)
    esperar("la salida dos veces: 400", c == 400, f"{c} {js}")

    c, js = pedir("POST", "/api/asistencia/presentes", {"fecha": dia.isoformat(), "hora": "08:00"}, personal)
    esperar("presentes de todos los que faltaban", c == 200 and js["cantidad"] == len(faltan) - 1, f"{c} {js} (faltaban {len(faltan)})")
    c, js = pedir("GET", f"/api/asistencia?fecha={dia.isoformat()}", token=personal)
    esperar("ya no falta nadie ese día", c == 200 and js["sinCargar"] == [], f"{c}")

# ---------------- Pañol ----------------

c, js = pedir("GET", "/api/panol/opciones", token=panol)
esperar("opciones para una entrega", c == 200 and js["herramientas"] and js["trabajadores"], f"{c}")
herramienta = js["herramientas"][0]
trabajador = js["trabajadores"][0]["id"]
obra = js["obras"][0]["id"] if js["obras"] else None

c, js = pedir("POST", "/api/panol/entregas", {"herramientaId": herramienta["id"], "trabajadorId": trabajador,
                                             "cantidad": herramienta["disponible"] + 1, "estadoInicial": "Buen estado"}, panol)
esperar("más de lo que hay: 400 con el stock disponible", c == 400 and "Stock insuficiente" in js["error"], f"{c} {js}")

c, js = pedir("POST", "/api/panol/entregas", {"herramientaId": herramienta["id"], "trabajadorId": trabajador, "obraId": obra,
                                             "cantidad": 1, "estadoInicial": "Buen estado", "observaciones": "prueba"}, panol)
esperar("entregar una herramienta", c == 200 and js["id"], f"{c} {js}")
nueva = js["id"]

c, js = pedir("GET", "/api/panol/opciones", token=panol)
despues = next((h for h in js["herramientas"] if h["id"] == herramienta["id"]), {"disponible": 0})
esperar("bajó el stock disponible", despues["disponible"] == herramienta["disponible"] - 1, f"{herramienta} -> {despues}")

c, js = pedir("GET", "/api/panol/entregas", token=panol)
esperar("la entrega aparece entre las pendientes", c == 200 and any(e["id"] == nueva for e in js["entregas"]) and js["puedeEditar"], f"{c}")

c, js = pedir("POST", f"/api/panol/entregas/{nueva}/devolucion", {"cantidad": 2, "estado": "BuenEstado"}, panol)
esperar("devolver más de lo entregado: 400", c == 400 and "pendiente" in js["error"], f"{c} {js}")
c, js = pedir("POST", f"/api/panol/entregas/{nueva}/devolucion", {"cantidad": 1, "estado": "Rota"}, panol)
esperar("estado de devolución inventado: 400", c == 400, f"{c} {js}")
esperar("devolver la herramienta", pedir("POST", f"/api/panol/entregas/{nueva}/devolucion", {"cantidad": 1, "estado": "BuenEstado"}, panol)[0] == 200)

c, js = pedir("GET", f"/api/panol/entregas/{nueva}", token=panol)
esperar("la entrega quedó sin pendiente", c == 200 and js["pendiente"] == 0 and js["estado"] == "DevueltaTotal", f"{c} {js}")

# Cargada sin señal y enviada más tarde: queda la fecha y hora en que se cargó en el celular
hace_un_rato = (datetime.datetime.now(datetime.timezone(datetime.timedelta(hours=-3))) - datetime.timedelta(hours=2)).strftime("%Y-%m-%d %H:%M")
c, js = pedir("POST", "/api/panol/entregas", {"herramientaId": herramienta["id"], "trabajadorId": trabajador, "cantidad": 1,
                                             "estadoInicial": "Buen estado", "fechaHora": hace_un_rato}, panol)
esperar("entregar con la hora del celular", c == 200 and js["id"], f"{c} {js}")
atrasada = js["id"]
c, js = pedir("GET", f"/api/panol/entregas/{atrasada}", token=panol)
esperar("la entrega queda con la hora del celular", c == 200 and js["fechaHora"] == hace_un_rato, f"{c} {js}")
c, js = pedir("POST", f"/api/panol/entregas/{atrasada}/devolucion", {"cantidad": 1, "estado": "BuenEstado", "fechaHora": "ayer a la tarde"}, panol)
esperar("fecha y hora mal escritas: 400", c == 400, f"{c} {js}")
esperar("devolver con la hora del celular", pedir("POST", f"/api/panol/entregas/{atrasada}/devolucion",
                                                    {"cantidad": 1, "estado": "BuenEstado", "fechaHora": hace_un_rato}, panol)[0] == 200)
c, js = pedir("POST", "/api/panol/entregas", {"herramientaId": herramienta["id"], "trabajadorId": trabajador, "cantidad": 1,
                                             "estadoInicial": "Buen estado", "fechaHora": "2099-01-01 10:00"}, panol)
futura = js["id"] if c == 200 else None
c2, js2 = pedir("GET", f"/api/panol/entregas/{futura}", token=panol)
esperar("una hora del futuro queda como ahora", c == 200 and c2 == 200 and js2["fechaHora"] < "2099", f"{c} {js2}")
if futura:
    pedir("POST", f"/api/panol/entregas/{futura}/devolucion", {"cantidad": 1, "estado": "BuenEstado"}, panol)

c, js = pedir("GET", "/api/panol/entregas/999999", token=panol)
esperar("entrega inexistente: 404", c == 404, f"{c} {js}")

c, js = pedir("GET", "/api/panol/entregas", token=supervisor)
esperar("supervisor ve el pañol sin poder editar", c == 200 and js["puedeEditar"] is False, f"{c}")

# ---------------- Envíos repetidos (app sin señal) ----------------
# Si la señal se corta justo cuando la web contesta, la app reenvía con el mismo código: no tiene que cargarse dos veces.

c, js = pedir("GET", "/api/panol/opciones", token=panol)
herramienta = next(h for h in js["herramientas"] if h["disponible"] >= 2)
codigo_envio = str(uuid.uuid4())
pedido_entrega = {"herramientaId": herramienta["id"], "trabajadorId": trabajador, "cantidad": 1, "estadoInicial": "Buen estado"}
c1, js1 = pedir("POST", "/api/panol/entregas", pedido_entrega, panol, {"X-Operacion-Id": codigo_envio})
repetida_1 = ULTIMOS_ENCABEZADOS.get("X-Operacion-Repetida")
c2, js2 = pedir("POST", "/api/panol/entregas", pedido_entrega, panol, {"X-Operacion-Id": codigo_envio})
repetida_2 = ULTIMOS_ENCABEZADOS.get("X-Operacion-Repetida")
esperar("la primera vez se carga", c1 == 200 and js1["id"] and repetida_1 is None, f"{c1} {js1}")
esperar("la segunda vez devuelve lo mismo sin cargar", c2 == 200 and js2 == js1 and repetida_2 == "1", f"{c2} {js2} {repetida_2}")
c, js = pedir("GET", "/api/panol/opciones", token=panol)
despues = next((h for h in js["herramientas"] if h["id"] == herramienta["id"]), {"disponible": 0})
esperar("el stock bajó una sola vez", despues["disponible"] == herramienta["disponible"] - 1, f"{herramienta['disponible']} -> {despues['disponible']}")
c, js = pedir("GET", "/api/panol/entregas", token=panol)
esperar("quedó una sola entrega nueva", sum(1 for e in js["entregas"] if e["id"] == js1["id"]) == 1)

c, js = pedir("POST", "/api/panol/entregas", pedido_entrega, panol, {"X-Operacion-Id": "cualquier-cosa"})
esperar("código de envío inválido: 400", c == 400 and js.get("codigo") == "operacion_invalida", f"{c} {js}")

c, js = pedir("POST", f"/api/panol/entregas/{js1['id']}/devolucion", {"cantidad": 1, "estado": "BuenEstado"}, admin, {"X-Operacion-Id": codigo_envio})
esperar("el mismo código para otra cosa u otro usuario: 409", c == 409 and js.get("codigo") == "operacion_repetida_distinta", f"{c} {js}")

codigo_error = str(uuid.uuid4())
c1, js1 = pedir("POST", f"/api/panol/entregas/{js2['id']}/devolucion", {"cantidad": 5, "estado": "BuenEstado"}, panol, {"X-Operacion-Id": codigo_error})
c2, js2b = pedir("POST", f"/api/panol/entregas/{js2['id']}/devolucion", {"cantidad": 5, "estado": "BuenEstado"}, panol, {"X-Operacion-Id": codigo_error})
esperar("un error de datos se repite igual", c1 == 400 and c2 == 400 and js1 == js2b, f"{c1} {js1} / {c2} {js2b}")

codigo_ok = str(uuid.uuid4())
c, js = pedir("POST", f"/api/panol/entregas/{js2['id']}/devolucion", {"cantidad": 1, "estado": "BuenEstado"}, panol, {"X-Operacion-Id": codigo_ok})
esperar("con otro código se devuelve bien", c == 200, f"{c} {js}")

# ---------------- Bloqueo por intentos ----------------

codigos = [ingresar("nadie-de-prueba", "mal")[0] for _ in range(6)]
esperar("después de 5 fallos bloquea (429)", codigos[:5] == [401] * 5 and codigos[5] == 429, codigos)

print()
if fallas:
    print(f"{len(fallas)} prueba(s) fallaron:")
    for f in fallas:
        print(" -", f)
    sys.exit(1)
print("Todas las pruebas de la API pasaron.")
