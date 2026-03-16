using Gestion_Usuarios.Models;
using Gestion_Usuarios.Models.Tramites;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore; 
using System.IO;
using System.IO.Compression;
using System.Security.Claims;

namespace Gestion_Usuarios.Controllers
{
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class TramitesController : Controller
    {
        private readonly ContextDb _context;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public TramitesController(ContextDb context, IWebHostEnvironment webHostEnvironment)
        {
            _context = context;
            _webHostEnvironment = webHostEnvironment;
        }
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [Authorize(Roles = "STUDENT")]
        public IActionResult Inicio() => View();

        [Authorize(Roles = "STUDENT")]
        public IActionResult Solicitar() => View();

        [Authorize(Roles = "STUDENT")]
        public IActionResult MisTramites()
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userIdClaim))
                return RedirectToAction("Login", "Account");

            int userIdActual = int.Parse(userIdClaim);
            var historial = _context.Set<DetalleSolicitudViewModel>()
                .FromSqlInterpolated($"EXEC sp_tramites @Option='tramites_solicitud_getbyalumno', @ID={userIdActual}")
                .AsEnumerable()
                .ToList();

            return View(historial);
        }
        [HttpGet]
        public async Task<IActionResult> ValidarMatricula()
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim))
                    return Json(new { success = false, message = "Sesión no válida." });

                int userId = int.Parse(userIdClaim);
                var infoAlumno = _context.Set<InfoAlumnoViewModel>()
                    .FromSqlInterpolated($"EXEC sp_tramites @Option='tramites_alumno_get_info_escolar', @ID={userId}")
                    .AsEnumerable()
                    .FirstOrDefault();

                if (infoAlumno != null)
                {
                    return Json(new
                    {
                        success = true,
                        nombre = infoAlumno.Nombre,
                        matricula = infoAlumno.Matricula,
                        grado = infoAlumno.Grado,
                        grupo = infoAlumno.Grupo
                    });
                }

                return Json(new { success = false, message = "No se encontraron datos escolares." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error: " + ex.Message });
            }
        }
        [HttpPost]
        [RequestSizeLimit(104857600)]
        public async Task<IActionResult> GuardarSolicitud(List<IFormFile> archivos)
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userIdStr)) return Unauthorized();
            int userIdActual = int.Parse(userIdStr);

            if (!int.TryParse(Request.Form["id_tramite"], out int idTramiteLocal))
                return BadRequest("ID de trámite no válido.");

            try
            {
                var info = _context.Set<InfoAlumnoViewModel>()
                    .FromSqlInterpolated($"EXEC sp_tramites @Option='tramites_alumno_get_info_escolar', @ID={userIdActual}")
                    .AsEnumerable().FirstOrDefault();

                if (info == null) return BadRequest("No se encontraron datos escolares.");

                string nombreCarpetaMaestra = $"{info.Matricula}_{info.Nombre.Replace(" ", "_")}";
                string pathMaestra = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "tramites", nombreCarpetaMaestra);

                string pathZipsRaiz = Path.Combine(pathMaestra, "Carpetas_ZIP");
                string pathIndividuales = Path.Combine(pathMaestra, "Archivos_Individuales");

                if (!Directory.Exists(pathMaestra)) Directory.CreateDirectory(pathMaestra);
                if (!Directory.Exists(pathZipsRaiz)) Directory.CreateDirectory(pathZipsRaiz);
                if (!Directory.Exists(pathIndividuales)) Directory.CreateDirectory(pathIndividuales);

                string fechaHoy = DateTime.Now.ToString("dd-MM-yyyy");
                string nombreTramite = idTramiteLocal switch
                {
                    1 => "Tramite_de_Titulo",
                    2 => "Certificacion_de_Estudios",
                    3 => "Cursos_de_Extension",
                    4 => "Cursos_Empresariales",
                    5 => "Cursos_Regulares",
                    6 => "Inscripcion_Bachillerato",
                    7 => "Reconocimiento_Competencia",
                    _ => "Tramite_General"
                };
                string nombreCarpetaTramite = $"{nombreTramite.Replace(" ", "_")}_{fechaHoy}_{DateTime.Now:HHmm}";

                string folderPathTramite = Path.Combine(pathZipsRaiz, nombreCarpetaTramite);
                if (!Directory.Exists(folderPathTramite)) Directory.CreateDirectory(folderPathTramite);

                string rutaRelativaBD = Path.Combine(nombreCarpetaMaestra, "Carpetas_ZIP", nombreCarpetaTramite);

                var resultadoCabecera = _context.Set<TramiteResult>()
                    .FromSqlInterpolated($"EXEC sp_tramites @Option='tramites_solicitud_insert', @ID={userIdActual}, @TramiteID={idTramiteLocal}, @ArchivoPath={rutaRelativaBD}")
                    .AsEnumerable()
                    .FirstOrDefault();

                if (resultadoCabecera == null || resultadoCabecera.Id <= 0)
                    return BadRequest("Error al registrar la solicitud en la base de datos.");

                int nuevaSolicitudId = resultadoCabecera.Id;

                var requisitos = await _context.CE_TramitesRequisitos
                    .Where(r => r.id_tramite == idTramiteLocal)
                    .OrderBy(r => r.id_requisito).ToListAsync();

                int indexArchivoActual = 0;
                foreach (var req in requisitos)
                {
                    string estatusDoc = "Pendiente";
                    string? fileNameFinal = null;

                    bool requiereArchivo = !req.nombre_documento.ToLower().Contains("foto") &&
                                         !req.nombre_documento.ToLower().Contains("fotografía");

                    if (requiereArchivo && archivos != null && indexArchivoActual < archivos.Count)
                    {
                        var archivoActual = archivos[indexArchivoActual];
                        string extension = Path.GetExtension(archivoActual.FileName).ToLower();
                        string nombreLimpioReq = req.nombre_documento.Replace(" ", "_").Replace("/", "_");

                        fileNameFinal = $"{nombreLimpioReq}_{fechaHoy}{extension}";

                        string fullPathTramite = Path.Combine(folderPathTramite, fileNameFinal);
                        using (var stream = new FileStream(fullPathTramite, FileMode.Create))
                        {
                            await archivoActual.CopyToAsync(stream);
                        }

                        string fullPathIndividual = Path.Combine(pathIndividuales, fileNameFinal);
                        System.IO.File.Copy(fullPathTramite, fullPathIndividual, true);

                        indexArchivoActual++;
                    }
                    else if (!requiereArchivo)
                    {
                        estatusDoc = "Entrega Física";
                    }

                    await _context.Database.ExecuteSqlInterpolatedAsync(
                        $"EXEC sp_tramites @Option='tramites_detalle_documento_insert', @ID={nuevaSolicitudId}, @RequisitoID={req.id_requisito}, @Estatus={estatusDoc}, @NombreArchivo={fileNameFinal}"
                    );
                }

                return Json(new { success = true, message = "¡Solicitud enviada con éxito!", folio = nuevaSolicitudId });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error interno: " + ex.Message });
            }
        }
        [Authorize(Roles = "Administrativo")]
        public async Task<IActionResult> Admin(string estatus = "Todos")
        {
            try
            {
                var listado = _context.Set<DetalleSolicitudViewModel>()
                    .FromSqlInterpolated($"EXEC sp_tramites @Option='tramites_admin_get_solicitudes'")
                    .AsEnumerable()
                    .ToList();

                if (estatus != "Todos")
                {
                    listado = listado.Where(x => x.Estatus == estatus).ToList();
                }

                ViewBag.EstatusActual = estatus;
                return View(listado);
            }
            catch (Exception ex)
            {
                return Content($"Error al cargar el panel: {ex.Message}");
            }
        }
        [HttpPost]
        public async Task<IActionResult> ActualizarEstatus(int id, string estatus, string observaciones)
        {
            try
            {
                await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"EXEC sp_tramites @Option='tramites_solicitud_update_estatus', @ID={id}, @Estatus={estatus}, @Observaciones={observaciones}"
                );

                return RedirectToAction("Admin");
            }
            catch (Exception ex)
            {
                return Content("Error al actualizar estatus: " + ex.Message);
            }
        }
        [HttpGet]
        public async Task<IActionResult> DescargarCarpeta(int idSolicitud, string matricula, string tipo)
        {
            var archivos = _context.Set<ArchivoDescargaViewModel>()
                .FromSqlInterpolated($"EXEC sp_tramites @Option='tramites_get_archivo_info', @ID={idSolicitud}")
                .AsEnumerable()
                .ToList();

            if (!archivos.Any()) return NotFound("No hay archivos para descargar.");

            string folderName = archivos.First().ArchivoPath;
            string folderPath = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "tramites", folderName);

            using (var memoryStream = new MemoryStream())
            {
                using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, true))
                {
                    foreach (var doc in archivos)
                    {
                        string filePath = Path.Combine(folderPath, doc.NombreArchivoFisico);

                        if (System.IO.File.Exists(filePath))
                        {
                            archive.CreateEntryFromFile(filePath, doc.NombreArchivoFisico);
                        }
                    }
                }

                string nombreZip = $"{tipo.Replace(" ", "_")}_{matricula}.zip";
                return File(memoryStream.ToArray(), "application/zip", nombreZip);
            }
        }
        [HttpGet]
        public async Task<IActionResult> ObtenerDetalleRequisitos(int idSolicitud)
        {
            try
            {
                var listadoFinal = await _context.Set<RequisitoRevisionViewModel>()
                    .FromSqlInterpolated($"EXEC sp_tramites @Option='tramites_admin_get_requisitos_solicitud', @ID={idSolicitud}")
                    .ToListAsync();

                return Json(listadoFinal);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }
        [HttpGet]
        public async Task<IActionResult> DescargarArchivoIndividual(int idSolicitud, int idRequisito, string matricula)
        {
            try
            {
                var doc = _context.Set<ArchivoDescargaViewModel>()
                    .FromSqlInterpolated($"EXEC sp_tramites @Option='tramites_get_archivo_info', @ID={idSolicitud}, @RequisitoID={idRequisito}")
                    .AsEnumerable()
                    .FirstOrDefault();

                if (doc == null)
                    return Json(new { success = false, message = "No se encontró el registro en la BD para esta solicitud y requisito." });

                string carpeta = doc.ArchivoPath?.Trim() ?? "";
                string archivoFisico = doc.NombreArchivoFisico?.Trim() ?? "";

                string path = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "tramites", carpeta, archivoFisico);

                if (!System.IO.File.Exists(path))
                {
                    return Json(new { success = false, message = "Archivo físico no encontrado", rutaBuscada = path });
                }

                string extension = Path.GetExtension(archivoFisico);
                string nombreDescarga = $"{doc.NombreRequisito.Replace(" ", "_")}_{matricula}{extension}";

                var fileBytes = await System.IO.File.ReadAllBytesAsync(path);

                return File(fileBytes, "application/octet-stream", nombreDescarga);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
        [HttpPost]
        public async Task<IActionResult> ActualizarEstatusDocumento([FromBody] System.Text.Json.JsonElement data)
        {
            try
            {
                int idSolicitudLocal = data.GetProperty("idSolicitud").GetInt32();
                int idRequisitoLocal = data.GetProperty("idRequisito").GetInt32();
                string estatusLocal = data.GetProperty("estatus").GetString();

                await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"EXEC sp_tramites @Option='tramites_detalle_documento_actualizar_estatus', @ID={idSolicitudLocal}, @RequisitoID={idRequisitoLocal}, @Estatus={estatusLocal}"
                );

                return Ok(new { success = true });
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }
        [HttpPost]
        [RequestSizeLimit(104857600)]
        public async Task<IActionResult> SubsanarDocumento(int idDetalle, int idSolicitud, IFormFile archivoNuevo)
        {
            try
            {
                if (archivoNuevo == null || archivoNuevo.Length == 0)
                    return Json(new { success = false, message = "Archivo no seleccionado." });

                var detalle = await _context.CE_TramitesDetalleDocumentos
                    .FirstOrDefaultAsync(d => d.id_solicitud == idSolicitud && d.id_requisito == idDetalle);
                var solicitud = await _context.CE_TramitesSolicitud.FindAsync(idSolicitud);
                var requisito = await _context.CE_TramitesRequisitos.FindAsync(idDetalle);

                if (detalle == null || solicitud == null || requisito == null)
                    return Json(new { success = false, message = "Datos no encontrados." });

                string folderPath = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "tramites", solicitud.tramites_solicitud_archivo_path);

                if (!string.IsNullOrEmpty(detalle.nombre_archivo_fisico))
                {
                    string oldPath = Path.Combine(folderPath, detalle.nombre_archivo_fisico);
                    if (System.IO.File.Exists(oldPath)) System.IO.File.Delete(oldPath);
                }

                string nombreLimpio = requisito.nombre_documento.Replace(" ", "_");
                string nuevoNombre = $"{nombreLimpio}_CORREGIDO_{DateTime.Now:yyyyMMddHHmmss}.pdf";
                string fullPath = Path.Combine(folderPath, nuevoNombre);

                using (var stream = new FileStream(fullPath, FileMode.Create))
                {
                    await archivoNuevo.CopyToAsync(stream);
                }

                await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"EXEC sp_tramites @Option='tramites_documento_subsanar', @ID={idSolicitud}, @RequisitoID={idDetalle}, @NombreArchivo={nuevoNombre}"
                );

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
        [HttpGet]
        public async Task<IActionResult> ObtenerRequisitosJson(int id)
        {
            try
            {
                var requisitos = await _context.Set<RequisitoSolicitudViewModel>()
                    .FromSqlInterpolated($"EXEC sp_tramites @Option='tramites_categoria_get_requisitos', @ID={id}")
                    .ToListAsync();

                var resultadoJS = requisitos.Select(r => new {
                    id_requisito = r.IdRequisito,
                    nombre_documento = r.NombreRequisito
                }).ToList();

                return Json(resultadoJS);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = ex.Message });
            }
        }
        [Authorize]
        public IActionResult Index()
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userIdClaim)) return RedirectToAction("Login", "Auth");

            int userId = int.Parse(userIdClaim);

            var userRole = User.FindFirstValue(ClaimTypes.Role);

            var user = _context.ManagementUsers
                               .AsNoTracking()
                               .FirstOrDefault(u => u.management_user_ID == userId);

            if (user == null) return RedirectToAction("AccessDenied", "Account");

            if (user.management_user_RoleID == 1002 || user.management_user_RoleID == 1)
            {
                return RedirectToAction("Admin");
            }

            return RedirectToAction("Inicio");
        }
    } // Fin de la Clase TramitesController
} // Fin del Namespace