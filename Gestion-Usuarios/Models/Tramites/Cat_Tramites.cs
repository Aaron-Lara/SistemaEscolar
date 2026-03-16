using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Gestion_Usuarios.Models.Tramites 
{
    [Table("CE_TramitesCategoria", Schema = "dbo")]
    public class Cat_Tramites
    {
        [Key]
        public int id_tramite { get; set; }
        public string nombre_tramite { get; set; } = "";
        public string? descripcion_tramite { get; set; }
    }
}