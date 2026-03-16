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
    public class TramitesController : Controller
    {
        private readonly ContextDb _context;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public TramitesController(ContextDb context, IWebHostEnvironment webHostEnvironment)
        {
            _context = context;
            _webHostEnvironment = webHostEnvironment;
        }
        public IActionResult Inicio() => View();
        public IActionResult Solicitar() => View();

        public IActionResult MisTramites()
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userIdClaim))
                return RedirectToAction("Login", "Account");

            int userIdActual = int.Parse(userIdClaim);

            var historial = (from s in _context.CE_TramitesSolicitud
                             join t in _context.CE_TramitesCategoria on s.id_tramite equals t.id_tramite
                             where s.id_usuario_propietario == userIdActual
                             select new DetalleSolicitudViewModel
                             {
                                 Id = s.tramites_solicitud_id,
                                 IdTramite = s.id_tramite,
                                 Fecha = s.tramites_solicitud_fecha,
                                 Tipo = t.nombre_tramite,
                                 Estatus = s.tramites_solicitud_estatus,
                                 Observaciones = s.tramites_solicitud_observaciones,
                                 ArchivoPath = s.tramites_solicitud_archivo_path
                             })
                             .OrderByDescending(x => x.Fecha)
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
                string sql = @"
            SELECT TOP 1 
                p.management_person_FirstName + ' ' + p.management_person_LastNamePaternal AS Nombre,
                s.management_student_Matricula AS Matricula,
                -- Lógica para separar '9A': el primer caracter es grado, el segundo es grupo
                LEFT(g.management_group_Code, LEN(g.management_group_Code) - 1) AS Grado,
                RIGHT(g.management_group_Code, 1) AS Grupo
            FROM management_user_table u
            INNER JOIN management_person_table p ON u.management_user_PersonID = p.management_person_ID
            INNER JOIN management_student_table s ON p.management_person_ID = s.management_student_PersonID
            INNER JOIN management_group_table g ON s.management_student_GroupID = g.management_group_ID
            WHERE u.management_user_ID = @p0";

                using (var command = _context.Database.GetDbConnection().CreateCommand())
                {
                    command.CommandText = sql;
                    var param = command.CreateParameter();
                    param.ParameterName = "@p0";
                    param.Value = userId;
                    command.Parameters.Add(param);

                    await _context.Database.OpenConnectionAsync();
                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            return Json(new
                            {
                                success = true,
                                nombre = reader["Nombre"].ToString(),
                                matricula = reader["Matricula"].ToString(),
                                grado = reader["Grado"].ToString(),
                                grupo = reader["Grupo"].ToString()
                            });
                        }
                    }
                }
                return Json(new { success = false, message = "No se encontró el grupo del alumno." });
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

            string idTramiteStr = Request.Form["id_tramite"];
            int idTramiteLocal = int.Parse(idTramiteStr);

            try
            {
                string matriculaReal = "";
                string gradoReal = "";
                string grupoReal = "";

                string sql = @"
            SELECT TOP 1 
                s.management_student_Matricula AS Matricula,
                LEFT(g.management_group_Code, LEN(g.management_group_Code) - 1) AS Grado,
                RIGHT(g.management_group_Code, 1) AS Grupo
            FROM management_user_table u
            INNER JOIN management_person_table p ON u.management_user_PersonID = p.management_person_ID
            INNER JOIN management_student_table s ON p.management_person_ID = s.management_student_PersonID
            INNER JOIN management_group_table g ON s.management_student_GroupID = g.management_group_ID
            WHERE u.management_user_ID = @p0";

                using (var command = _context.Database.GetDbConnection().CreateCommand())
                {
                    command.CommandText = sql;
                    var param = command.CreateParameter();
                    param.ParameterName = "@p0";
                    param.Value = userIdActual;
                    command.Parameters.Add(param);

                    await _context.Database.OpenConnectionAsync();
                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            matriculaReal = reader["Matricula"].ToString();
                            gradoReal = reader["Grado"].ToString();
                            grupoReal = reader["Grupo"].ToString();
                        }
                        else
                        {
                            return BadRequest("No se encontraron datos escolares vinculados a tu cuenta.");
                        }
                    }
                }
                var extensionesPermitidas = new[] { ".pdf" };
                if (archivos != null)
                {
                    foreach (var archivo in archivos)
                    {
                        var extension = Path.GetExtension(archivo.FileName).ToLower();
                        if (!extensionesPermitidas.Contains(extension))
                            return BadRequest($"El archivo {archivo.FileName} no es un PDF.");
                    }
                }
                string folderName = $"{idTramiteLocal}_{matriculaReal}_{DateTime.Now:yyyyMMddHHmm}";

                var nuevaSolicitud = new Solicitud
                {
                    id_usuario_propietario = userIdActual,
                    id_tramite = idTramiteLocal,
                    tramites_solicitud_fecha = DateTime.Now,
                    tramites_solicitud_estatus = "Pendiente",
                    tramites_solicitud_archivo_path = folderName
                };
                _context.CE_TramitesSolicitud.Add(nuevaSolicitud);
                await _context.SaveChangesAsync();

                string folderPath = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "tramites", folderName);
                if (!Directory.Exists(folderPath)) Directory.CreateDirectory(folderPath);

                int indexArchivoActual = 0;
                var requisitos = await _context.CE_TramitesRequisitos
                    .Where(r => r.id_tramite == idTramiteLocal)
                    .OrderBy(r => r.id_requisito).ToListAsync();

                foreach (var req in requisitos)
                {
                    var detalleDoc = new DetalleDocumentos
                    {
                        id_solicitud = nuevaSolicitud.tramites_solicitud_id,
                        id_requisito = req.id_requisito,
                        estatus_documento = "Pendiente"
                    };

                    bool requiereArchivo = !req.nombre_documento.ToLower().Contains("foto");

                    if (requiereArchivo && archivos != null)
                    {
                        if (indexArchivoActual < archivos.Count)
                        {
                            var archivoActual = archivos[indexArchivoActual];
                            string extension = Path.GetExtension(archivoActual.FileName).ToLower();
                            string fileName = $"{req.nombre_documento.Replace(" ", "_")}_{matriculaReal}_{DateTime.Now:yyyyMMddHHmmss}{extension}";

                            using (var stream = new FileStream(Path.Combine(folderPath, fileName), FileMode.Create))
                            {
                                await archivoActual.CopyToAsync(stream);
                            }
                            detalleDoc.nombre_archivo_fisico = fileName;
                            indexArchivoActual++;
                        }
                    }
                    else
                    {
                        detalleDoc.nombre_archivo_fisico = null;
                        detalleDoc.estatus_documento = "Entrega Física";
                    }

                    _context.CE_TramitesDetalleDocumentos.Add(detalleDoc);
                }

                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "¡Solicitud enviada con éxito!" });

            }
            catch (Exception ex)
            {
                var mensajeCompleto = ex.Message;
                if (ex.InnerException != null) mensajeCompleto += " | INNER: " + ex.InnerException.Message;
                return Json(new { success = false, message = "Error: " + ex.Message });
            }
        }
        public async Task<IActionResult> Admin(string estatus = "Todos")
        {
            try
            {
                var listado = new List<DetalleSolicitudViewModel>();

                string sql = @"
            SELECT 
                s.tramites_solicitud_id AS Id,
                s.id_tramite AS IdTramite,
                p.management_person_FirstName + ' ' + p.management_person_LastNamePaternal AS Nombre,
                stu.management_student_Matricula AS Matricula,
                0 AS Grado, 
                g.management_group_Code AS Grupo,
                s.tramites_solicitud_fecha AS Fecha,
                t.nombre_tramite AS Tipo,
                ISNULL(s.tramites_solicitud_estatus, 'Pendiente') AS Estatus,
                ISNULL(s.tramites_solicitud_archivo_path, '') AS ArchivoPath,
                ISNULL(s.tramites_solicitud_observaciones, 'Sin observaciones') AS Observaciones
            FROM CE_TramitesSolicitud s
            INNER JOIN CE_TramitesCategoria t ON s.id_tramite = t.id_tramite
            INNER JOIN management_user_table u ON s.id_usuario_propietario = u.management_user_ID
            INNER JOIN management_person_table p ON u.management_user_PersonID = p.management_person_ID
            INNER JOIN management_student_table stu ON p.management_person_ID = stu.management_student_PersonID
            INNER JOIN management_group_table g ON stu.management_student_GroupID = g.management_group_ID";

                using (var command = _context.Database.GetDbConnection().CreateCommand())
                {
                    command.CommandText = sql;
                    await _context.Database.OpenConnectionAsync();

                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            string grupoOriginal = reader["Grupo"].ToString() ?? "";
                            string soloNumeros = new string(grupoOriginal.Where(char.IsDigit).ToArray());
                            int gradoCalculado = 0;
                            int.TryParse(soloNumeros, out gradoCalculado);
                            string soloLetras = new string(grupoOriginal.Where(char.IsLetter).ToArray());

                            listado.Add(new DetalleSolicitudViewModel
                            {
                                Id = (int)reader["Id"],
                                IdTramite = (int)reader["IdTramite"],
                                Nombre = reader["Nombre"].ToString(),
                                Matricula = reader["Matricula"].ToString(),
                                Grado = gradoCalculado,
                                Grupo = soloLetras,
                                Fecha = (DateTime)reader["Fecha"],
                                Tipo = reader["Tipo"].ToString(),
                                Estatus = reader["Estatus"].ToString(),
                                ArchivoPath = reader["ArchivoPath"].ToString(),
                                Observaciones = reader["Observaciones"].ToString()
                            });
                        }
                    }
                }
                ViewBag.EstatusActual = "Pendiente";
                return View(listado.OrderByDescending(x => x.Fecha).ToList());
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
                var solicitud = await _context.CE_TramitesSolicitud.FindAsync(id);

                if (solicitud != null)
                {
                    solicitud.tramites_solicitud_estatus = estatus;
                    solicitud.tramites_solicitud_observaciones = observaciones ?? "";

                    await _context.SaveChangesAsync();
                }

                return RedirectToAction("Admin");
            }
            catch (Exception ex)
            {
                return Content("Error al actualizar estatus: " + ex.Message);
            }
        }

        [HttpGet]
        public async Task<IActionResult> DescargarCarpeta(string folderName, string matricula, string tipo)
        {
            var solicitud = await _context.CE_TramitesSolicitud
                .FirstOrDefaultAsync(s => s.tramites_solicitud_archivo_path == folderName);

            if (solicitud == null) return NotFound("Registro no encontrado.");
            string folderPath = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "tramites", folderName);

            if (!Directory.Exists(folderPath)) return NotFound("La carpeta física no existe.");
            var documentosValidos = await _context.CE_TramitesDetalleDocumentos
                .Where(d => d.id_solicitud == solicitud.tramites_solicitud_id && !string.IsNullOrEmpty(d.nombre_archivo_fisico))
                .Select(d => d.nombre_archivo_fisico)
                .ToListAsync();

            using (var memoryStream = new MemoryStream())
            {
                using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, true))
                {
                    foreach (var nombreArchivo in documentosValidos)
                    {
                        string filePath = Path.Combine(folderPath, nombreArchivo);
                        if (System.IO.File.Exists(filePath))
                        {
                            archive.CreateEntryFromFile(filePath, nombreArchivo);
                        }
                    }
                }

                string nombreZip = $"{tipo.Replace(" ", "_")}_{matricula}.zip";
                return File(memoryStream.ToArray(), "application/zip", nombreZip);
            }
        }
        [HttpGet]
        public async Task<IActionResult> ObtenerDetalleRequisitos(string folderName, int idTramite, int idSolicitud)
        {
            var consulta = await (from r in _context.CE_TramitesRequisitos
                                  join d in _context.CE_TramitesDetalleDocumentos on r.id_requisito equals d.id_requisito
                                  where d.id_solicitud == idSolicitud && r.id_tramite == idTramite
                                  select new
                                  {
                                      r.id_requisito,
                                      r.nombre_documento,
                                      d.estatus_documento,
                                      d.nombre_archivo_fisico
                                  })
                                  .OrderBy(x => x.id_requisito)
                                  .ToListAsync();

            var listadoFinal = new List<RequisitoRevisionViewModel>();

            foreach (var item in consulta)
            {
                bool esFoto = item.nombre_documento.ToLower().Contains("foto") ||
                              item.nombre_documento.ToLower().Contains("fotografía");

                listadoFinal.Add(new RequisitoRevisionViewModel
                {
                    IdRequisito = item.id_requisito,
                    NombreRequisito = item.nombre_documento,
                    EsFotografia = esFoto,
                    NombreArchivoFisico = item.nombre_archivo_fisico,
                    ArchivoExiste = !string.IsNullOrEmpty(item.nombre_archivo_fisico),
                    Estatus = item.estatus_documento
                });
            }
            return Json(listadoFinal);
        }
        [HttpGet]
        public async Task<IActionResult> DescargarArchivoIndividual(string folderName, string fileName, string matricula, string tipo)
        {
            try
            {
                string path = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "tramites", folderName.Trim(), fileName.Trim());
                if (!System.IO.File.Exists(path))
                {
                    return NotFound("El archivo físico no se encuentra en el servidor.");
                }
                string nombreDocumento = tipo.Replace(" ", "_")
                                                     .Replace("/", "-")
                                                     .Trim();
                string extension = Path.GetExtension(fileName);
                string nombreFinal = $"{nombreDocumento}_{matricula}{extension}";

                var fileBytes = await System.IO.File.ReadAllBytesAsync(path);
                return File(fileBytes, "application/octet-stream", nombreFinal);
            }
            catch (Exception ex)
            {
                return Content("Error: " + ex.Message);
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
                var detalle = await _context.CE_TramitesDetalleDocumentos
                    .FirstOrDefaultAsync(d => d.id_solicitud == idSolicitudLocal && d.id_requisito == idRequisitoLocal);

                if (detalle != null)
                {
                    detalle.estatus_documento = estatusLocal;
                    detalle.fecha_validacion = DateTime.Now;

                    await _context.SaveChangesAsync();
                    return Ok(new { success = true });
                }

                return NotFound(new { message = "No se encontró el detalle del documento." });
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
                detalle.estatus_documento = "Pendiente";
                detalle.nombre_archivo_fisico = nuevoNombre;
                detalle.motivo_rechazo = null;
                solicitud.tramites_solicitud_estatus = "Pendiente";

                await _context.SaveChangesAsync();
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
        [HttpGet]
        public async Task<JsonResult> ObtenerRequisitosJson(int id)
        {
            var requisitos = await _context.CE_TramitesRequisitos
                .Where(r => r.id_tramite == id)
                .OrderBy(r => r.id_requisito)
                .Select(r => new {
                    r.id_requisito,
                    r.nombre_documento
                })
                .ToListAsync();

            return Json(requisitos);
        }
        [Authorize]
        public IActionResult Index()
        {

            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userIdClaim)) return RedirectToAction("Login", "Auth");

            int userId = int.Parse(userIdClaim);
            var user = _context.ManagementUsers
                               .AsNoTracking()
                               .FirstOrDefault(u => u.management_user_ID == userId);

            if (user == null) return RedirectToAction("AccessDenied", "Account");
            if (user.management_user_RoleID == 1002 || user.management_user_RoleID == 1)
            {
                return RedirectToAction("Admin");
            }

            if (user.management_user_RoleID == 2)
            {
                return RedirectToAction("Inicio");
            }
            return RedirectToAction("Inicio");
        }

    } // Fin de la Clase TramitesController
} // Fin del Namespace