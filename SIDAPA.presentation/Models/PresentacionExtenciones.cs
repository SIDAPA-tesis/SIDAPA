using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using SIDAPA.domain.Enums.Core;

namespace SIDAPA.presentation.Models
{
    public static class PresentacionExtenciones
    {
        /// <summary>Color contextual de Bootstrap (danger, warning…) para badges y fondos de la urgencia.</summary>
        public static string ColorBootstrap(this UrgenciaEnum u) => u switch
        {
            UrgenciaEnum.Vencido => "danger",
            UrgenciaEnum.Proximo => "warning",
            UrgenciaEnum.EnTiempo => "success",
            _ => "secondary"
        };

        public static string Etiqueta(this UrgenciaEnum u) => u switch
        {
            UrgenciaEnum.Vencido => "Vencido",
            UrgenciaEnum.Proximo => "Próximo",
            UrgenciaEnum.EnTiempo => "En tiempo",
            _ => "Completado",
        };

        public static string Etiqueta(this ClaveStateEnum e) => e switch
        {
            ClaveStateEnum.Activo => "Activo",
            ClaveStateEnum.PorVencer => "Por vencer",
            _ => "Inactivo"
        };

        public static string Etiqueta(this ClaveTypeEnum t) => t switch
        {
            ClaveTypeEnum.FraccionArancelaria => "Fracción arancelaria",
            ClaveTypeEnum.ClavePedimento => "Clave de pedimento",
            _ => "Patente aduanal"
        };

        public static string ColorBootstrap(this DocumentStatusEnum e) => e switch
        {
            DocumentStatusEnum.CORRECTO => "success",
            DocumentStatusEnum.FALTANTE => "warning",
            DocumentStatusEnum.ERROR => "danger",
            _ => "secondary"
        };

        public static string Etiqueta(this DocumentStatusEnum e) => e switch
        {
            DocumentStatusEnum.CORRECTO => "Correcto",
            DocumentStatusEnum.FALTANTE => "Faltante",
            DocumentStatusEnum.ERROR => "Con error",
            _ => "Recibido"
        };

        public static string ColorBootstrap(this ReferenciaStatusEnum e) => e switch
        {
            ReferenciaStatusEnum.RECIBIDA => "primary",
            ReferenciaStatusEnum.EN_REVISION => "info",
            ReferenciaStatusEnum.EN_ESPERA_DE_DOCUMENTOS => "warning",
            ReferenciaStatusEnum.EXPEDIENTE_COMPLETO => "success",
            _ => "secondary"
        };

        public static string Texto(this DateOnly f) => f.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        public static string TextoCorto(this DateOnly f) => f.ToString("dd/MM", CultureInfo.InvariantCulture);
        public static string Iso(this DateOnly f) => f.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>«a, b y c». La lista no puede venir vacía.</summary>
        public static string Enumerar(this IReadOnlyList<string> elementos)
        {
            if (elementos.Count == 1)
                return elementos[0];

            var ultimo = elementos[^1];
            // «e» y no «y» antes de i: moneda e incoterm.
            return $"{string.Join(", ", elementos.SkipLast(1))} {(ultimo.StartsWith('i') ? "e" : "y")} {ultimo}";
        }
    }
}
