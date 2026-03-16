using Microsoft.EntityFrameworkCore;
using Gestion_Usuarios.Models;
using Gestion_Usuarios.Models.Tramites;

namespace Gestion_Usuarios.Models
{
    public class ContextDb : DbContext
    {
        public ContextDb(DbContextOptions<ContextDb> options) : base(options)
        {
        }

        // 1. Solo dejamos la entidad que sí existe en la carpeta Models de ellos
        public DbSet<ManagementUser> ManagementUsers { get; set; }

        // 2. Tus 4 tablas de trámites
        public DbSet<Cat_Tramites> CE_TramitesCategoria { get; set; }
        public DbSet<Requisito_Tramite> CE_TramitesRequisitos { get; set; }
        public DbSet<Solicitud> CE_TramitesSolicitud { get; set; }
        public DbSet<DetalleDocumentos> CE_TramitesDetalleDocumentos { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configuramos la llave de la tabla de ellos
            modelBuilder.Entity<ManagementUser>().HasKey(u => u.management_user_ID);

            // Mapeamos tus tablas
            modelBuilder.Entity<Cat_Tramites>().ToTable("CE_TramitesCategoria");
            modelBuilder.Entity<Requisito_Tramite>().ToTable("CE_TramitesRequisitos");
            modelBuilder.Entity<Solicitud>().ToTable("CE_TramitesSolicitud");
            modelBuilder.Entity<DetalleDocumentos>().ToTable("CE_TramitesDetalleDocumentos");
        }
    }
}