using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Gestion_Usuarios.Models.Tramites
{
    [Table("CE_TramitesSolicitud", Schema = "dbo")]
    public class Solicitud
    {
        [Key]
        public int tramites_solicitud_id { get; set; }

        [Required]
        public int id_usuario_propietario { get; set; }

        public DateTime tramites_solicitud_fecha { get; set; } = DateTime.Now;

        [Required]
        public int id_tramite { get; set; }

        public string tramites_solicitud_estatus { get; set; } = "Pendiente";

        public string tramites_solicitud_archivo_path { get; set; } = "";

        public string? tramites_solicitud_observaciones { get; set; }

        // Mantenemos estos para guardar el grado/grupo al momento de la solicitud
        [NotMapped]
        public int grado_solicitud { get; set; }

        [NotMapped]
        public string grupo_solicitud { get; set; }
        // Relación con el catálogo (Para saber qué trámite es: Constancia, Titulación, etc.)
        [ForeignKey("id_tramite")]
        public virtual Cat_Tramites? Categoria { get; set; }
    }
}