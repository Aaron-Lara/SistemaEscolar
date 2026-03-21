using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

//TRAMITES
namespace Gestion_Usuarios.Models 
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