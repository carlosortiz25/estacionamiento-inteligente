using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

// ============================================================
//  Acceso a la base de datos (SQLite)
// ============================================================
static class BD
{
    static string cadena = "";
    public static string Ruta = "";

    public static void Inicializar()
    {
        Ruta = Path.Combine(Application.StartupPath, "estacionamiento.db");
        cadena = "Data Source=" + Ruta + ";Version=3;";

        Ejecutar("CREATE TABLE IF NOT EXISTS Registros (" +
                 "Id INTEGER PRIMARY KEY AUTOINCREMENT, " +
                 "HoraEntrada TEXT NOT NULL, " +
                 "HoraSalida TEXT, " +
                 "Monto REAL)");

        Ejecutar("CREATE TABLE IF NOT EXISTS Usuarios (" +
                 "Usuario TEXT PRIMARY KEY, " +
                 "Clave TEXT NOT NULL, " +
                 "Rol TEXT NOT NULL)");

        Ejecutar("CREATE TABLE IF NOT EXISTS Configuracion (" +
                 "Clave TEXT PRIMARY KEY, " +
                 "Valor TEXT NOT NULL)");

        // Usuarios y configuracion iniciales (solo se crean si todavia no existen)
        Ejecutar("INSERT OR IGNORE INTO Usuarios (Usuario, Clave, Rol) VALUES (@p0, @p1, @p2)",
                 "admin", Hash("admin123"), "Administrador");
        Ejecutar("INSERT OR IGNORE INTO Usuarios (Usuario, Clave, Rol) VALUES (@p0, @p1, @p2)",
                 "usuario", Hash("usuario123"), "Usuario");

        Ejecutar("INSERT OR IGNORE INTO Configuracion (Clave, Valor) VALUES (@p0, @p1)", "Tarifa", "50");
        Ejecutar("INSERT OR IGNORE INTO Configuracion (Clave, Valor) VALUES (@p0, @p1)", "Gracia", "0");
        Ejecutar("INSERT OR IGNORE INTO Configuracion (Clave, Valor) VALUES (@p0, @p1)", "Fraccion", "Hora");
        Ejecutar("INSERT OR IGNORE INTO Configuracion (Clave, Valor) VALUES (@p0, @p1)", "AlertaHoras", "3");
        Ejecutar("INSERT OR IGNORE INTO Configuracion (Clave, Valor) VALUES (@p0, @p1)", "AbrirTickets", "1");
        Ejecutar("INSERT OR IGNORE INTO Configuracion (Clave, Valor) VALUES (@p0, @p1)", "Aceleracion", "15");
    }

    // Las contrasenas no se guardan como texto, sino como un codigo hash
    public static string Hash(string texto)
    {
        using (SHA256 sha = SHA256.Create())
        {
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(texto));
            return BitConverter.ToString(bytes).Replace("-", "");
        }
    }

    // INSERT, UPDATE o DELETE. Los valores van como parametros (@p0, @p1, ...)
    public static void Ejecutar(string sql, params object[] valores)
    {
        using (SQLiteConnection con = new SQLiteConnection(cadena))
        {
            con.Open();
            using (SQLiteCommand cmd = new SQLiteCommand(sql, con))
            {
                for (int i = 0; i < valores.Length; i++)
                {
                    cmd.Parameters.AddWithValue("@p" + i, valores[i]);
                }
                cmd.ExecuteNonQuery();
            }
        }
    }

    // SELECT que devuelve un solo valor (un total, un conteo, un rol...)
    public static object Consultar(string sql, params object[] valores)
    {
        using (SQLiteConnection con = new SQLiteConnection(cadena))
        {
            con.Open();
            using (SQLiteCommand cmd = new SQLiteCommand(sql, con))
            {
                for (int i = 0; i < valores.Length; i++)
                {
                    cmd.Parameters.AddWithValue("@p" + i, valores[i]);
                }
                return cmd.ExecuteScalar();
            }
        }
    }

    // SELECT que devuelve una tabla completa
    public static DataTable Tabla(string sql)
    {
        using (SQLiteConnection con = new SQLiteConnection(cadena))
        {
            con.Open();
            SQLiteDataAdapter adaptador = new SQLiteDataAdapter(sql, con);
            DataTable tabla = new DataTable();
            adaptador.Fill(tabla);
            return tabla;
        }
    }

    // Inserta un registro nuevo y devuelve su ID
    public static int InsertarEntrada(string horaEntrada)
    {
        using (SQLiteConnection con = new SQLiteConnection(cadena))
        {
            con.Open();

            using (SQLiteCommand cmd = new SQLiteCommand("INSERT INTO Registros (HoraEntrada) VALUES (@entrada)", con))
            {
                cmd.Parameters.AddWithValue("@entrada", horaEntrada);
                cmd.ExecuteNonQuery();
            }

            using (SQLiteCommand cmd2 = new SQLiteCommand("SELECT last_insert_rowid()", con))
            {
                return Convert.ToInt32(cmd2.ExecuteScalar());
            }
        }
    }

    // Lee un valor de la tabla de configuracion ("" si no existe)
    public static string Config(string clave)
    {
        object valor = Consultar("SELECT Valor FROM Configuracion WHERE Clave = @p0", clave);

        if (valor == null)
        {
            return "";
        }
        return Convert.ToString(valor);
    }

    public static void GuardarConfig(string clave, string valor)
    {
        Ejecutar("INSERT OR REPLACE INTO Configuracion (Clave, Valor) VALUES (@p0, @p1)", clave, valor);
    }
}

// ============================================================
//  Logo de la aplicacion: una E negra sobre fondo amarillo
//  Se dibuja con codigo para usarlo como icono de las ventanas.
// ============================================================
static class LogoApp
{
    public static Icon Crear()
    {
        using (Bitmap imagen = new Bitmap(64, 64))
        using (Graphics g = Graphics.FromImage(imagen))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            // Fondo amarillo con esquinas redondeadas
            using (GraphicsPath fondo = new GraphicsPath())
            using (SolidBrush amarillo = new SolidBrush(Color.FromArgb(255, 210, 63)))
            {
                float d = 22;   // diametro de las esquinas
                fondo.AddArc(0, 0, d, d, 180, 90);
                fondo.AddArc(64 - d, 0, d, d, 270, 90);
                fondo.AddArc(64 - d, 64 - d, d, d, 0, 90);
                fondo.AddArc(0, 64 - d, d, d, 90, 90);
                fondo.CloseFigure();
                g.FillPath(amarillo, fondo);
            }

            // La E negra, centrada
            using (Font fuente = new Font("Arial", 46f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (StringFormat formato = new StringFormat())
            {
                formato.Alignment = StringAlignment.Center;
                formato.LineAlignment = StringAlignment.Center;
                g.DrawString("E", fuente, Brushes.Black, new RectangleF(0, 2, 64, 64), formato);
            }

            return Icon.FromHandle(imagen.GetHicon());
        }
    }
}

// ============================================================
//  Ventana de inicio de sesion (con bloqueo tras 3 intentos)
// ============================================================
class FormLogin : Form
{
    const int MAX_INTENTOS = 3;
    const int SEGUNDOS_BLOQUEO = 30;

    // Son estaticos para que se conserven aunque se cierre sesion y se vuelva a abrir el login
    static Dictionary<string, int> intentos = new Dictionary<string, int>();
    static Dictionary<string, DateTime> bloqueos = new Dictionary<string, DateTime>();

    TextBox txtUsuario;
    TextBox txtClave;
    Label lblError;

    public string Usuario = "";
    public string Rol = "";

    // Colores del diseno del login
    static readonly Color AmarilloLogin = Color.FromArgb(255, 210, 63);   // #FFD23F
    static readonly Color TextoOscuro = Color.FromArgb(31, 31, 31);       // #1F1F1F

    public FormLogin()
    {
        Text = "Iniciar sesión";
        Icon = LogoApp.Crear();
        ClientSize = new Size(900, 528);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        // ---------- Lado izquierdo: formulario sobre fondo amarillo ----------
        Panel panelIzquierdo = new Panel();
        panelIzquierdo.Location = new Point(0, 0);
        panelIzquierdo.Size = new Size(400, 528);
        panelIzquierdo.BackColor = AmarilloLogin;
        Controls.Add(panelIzquierdo);

        panelIzquierdo.Controls.Add(NuevaEtiqueta("Iniciar sesión", 48, 109, 21f, true));
        panelIzquierdo.Controls.Add(NuevaEtiqueta("Ingrese sus credenciales para continuar.", 48, 151, 10.5f, false));

        panelIzquierdo.Controls.Add(NuevaEtiqueta("Usuario:", 48, 199, 10.5f, true));
        txtUsuario = new TextBox();
        panelIzquierdo.Controls.Add(NuevoCampo(txtUsuario, 48, 223));

        panelIzquierdo.Controls.Add(NuevaEtiqueta("Contraseña:", 48, 281, 10.5f, true));
        txtClave = new TextBox();
        txtClave.UseSystemPasswordChar = true;   // muestra puntos en vez de letras
        panelIzquierdo.Controls.Add(NuevoCampo(txtClave, 48, 305));

        Button btnIngresar = NuevoBoton("Ingresar", 48, 375, true);
        btnIngresar.Click += Ingresar_Click;
        panelIzquierdo.Controls.Add(btnIngresar);

        Button btnSalir = NuevoBoton("Salir", 206, 375, false);
        btnSalir.DialogResult = DialogResult.Cancel;
        panelIzquierdo.Controls.Add(btnSalir);

        lblError = new Label();
        lblError.AutoSize = false;
        lblError.Location = new Point(48, 429);
        lblError.Size = new Size(304, 44);
        lblError.ForeColor = Color.FromArgb(139, 0, 0);
        lblError.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        panelIzquierdo.Controls.Add(lblError);

        // ---------- Lado derecho: titulo e imagen del estacionamiento ----------
        Panel panelDerecho = new Panel();
        panelDerecho.Location = new Point(400, 0);
        panelDerecho.Size = new Size(500, 528);
        panelDerecho.BackColor = Color.FromArgb(238, 242, 247);
        Controls.Add(panelDerecho);

        Panel barra = new Panel();
        barra.Location = new Point(32, 54);
        barra.Size = new Size(56, 6);
        barra.BackColor = AmarilloLogin;
        panelDerecho.Controls.Add(barra);

        Label tituloGrande = new Label();
        tituloGrande.Text = "ESTACIONAMIENTO" + Environment.NewLine + "INTELIGENTE";
        tituloGrande.Font = new Font("Segoe UI", 22.5f, FontStyle.Bold);
        tituloGrande.ForeColor = Color.FromArgb(20, 35, 60);
        tituloGrande.AutoSize = true;
        tituloGrande.Location = new Point(32, 70);
        panelDerecho.Controls.Add(tituloGrande);

        PictureBox imagen = new PictureBox();
        imagen.Location = new Point(32, 166);
        imagen.Size = new Size(436, 313);
        imagen.BackColor = panelDerecho.BackColor;
        imagen.Paint += Imagen_Paint;
        panelDerecho.Controls.Add(imagen);

        AcceptButton = btnIngresar;   // Enter = Ingresar
        CancelButton = btnSalir;      // Esc = Salir
    }

    // Etiqueta con la fuente del diseno (tamano en puntos)
    Label NuevaEtiqueta(string texto, int x, int y, float tamano, bool negrita)
    {
        FontStyle estilo = FontStyle.Regular;
        if (negrita)
        {
            estilo = FontStyle.Bold;
        }

        Label etiqueta = new Label();
        etiqueta.Text = texto;
        etiqueta.AutoSize = true;
        etiqueta.Location = new Point(x, y);
        etiqueta.Font = new Font("Segoe UI", tamano, estilo);
        etiqueta.ForeColor = TextoOscuro;
        return etiqueta;
    }

    // Cuadro de texto blanco con borde oscuro de 2 px (se dibuja en un panel)
    Panel NuevoCampo(TextBox caja, int x, int y)
    {
        Panel marco = new Panel();
        marco.Location = new Point(x, y);
        marco.Size = new Size(304, 42);
        marco.BackColor = Color.White;
        marco.Paint += Marco_Paint;

        caja.BorderStyle = BorderStyle.None;
        caja.Font = new Font("Segoe UI", 11.25f);
        caja.ForeColor = TextoOscuro;
        caja.Location = new Point(12, 10);
        caja.Width = 280;
        marco.Controls.Add(caja);

        return marco;
    }

    void Marco_Paint(object sender, PaintEventArgs e)
    {
        Panel marco = (Panel)sender;

        using (Pen lapiz = new Pen(TextoOscuro, 2))
        {
            e.Graphics.DrawRectangle(lapiz, 1, 1, marco.Width - 2, marco.Height - 2);
        }
    }

    // Boton plano: el principal es oscuro, el secundario tiene solo borde
    Button NuevoBoton(string texto, int x, int y, bool principal)
    {
        Button boton = new Button();
        boton.Text = texto;
        boton.Location = new Point(x, y);
        boton.Size = new Size(146, 44);
        boton.FlatStyle = FlatStyle.Flat;
        boton.FlatAppearance.BorderSize = 2;
        boton.FlatAppearance.BorderColor = TextoOscuro;
        boton.Font = new Font("Segoe UI", 11.25f, FontStyle.Bold);
        boton.Cursor = Cursors.Hand;

        if (principal)
        {
            boton.BackColor = TextoOscuro;
            boton.ForeColor = Color.White;
        }
        else
        {
            boton.BackColor = AmarilloLogin;
            boton.ForeColor = TextoOscuro;
        }

        return boton;
    }

    // ============================================================
    //  Dibujo de la imagen del estacionamiento (sin archivos de imagen)
    //  Todo se dibuja en un espacio de 460 x 330 y se escala al tamano del cuadro.
    // ============================================================

    void Imagen_Paint(object sender, PaintEventArgs e)
    {
        Control imagen = (Control)sender;
        Graphics g = e.Graphics;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(imagen.Width / 460f, imagen.Height / 330f);

        // Asfalto y borde
        Caja(g, "#3B424C", 0, 0, 460, 330, 12);

        using (GraphicsPath borde = RutaRedondeada(8, 8, 444, 314, 8))
        using (Pen lapizBorde = new Pen(ColorTranslator.FromHtml("#59616C"), 2))
        {
            g.DrawPath(lapizBorde, borde);
        }

        // Lineas de las 4 plazas
        using (Pen lineas = new Pen(Color.White, 3))
        {
            lineas.LineJoin = LineJoin.Round;
            g.DrawLines(lineas, new PointF[] { new PointF(30, 150), new PointF(30, 30),
                                               new PointF(410, 30), new PointF(410, 150) });
            g.DrawLine(lineas, 125, 30, 125, 150);
            g.DrawLine(lineas, 220, 30, 220, 150);
            g.DrawLine(lineas, 315, 30, 315, 150);
        }

        // Dos plazas ocupadas
        CocheVertical(g, 49.5f, "#E24B3B", "#C23A2C");
        CocheVertical(g, 239.5f, "#2F80ED", "#2467C2");

        // Luces de los sensores: rojo = ocupada, verde = libre
        Luz(g, "#FF5A5A", 77.5f, 164);
        Luz(g, "#3DDC84", 172.5f, 164);
        Luz(g, "#FF5A5A", 267.5f, 164);
        Luz(g, "#3DDC84", 362.5f, 164);

        // Linea central del carril
        using (Pen centro = new Pen(ColorTranslator.FromHtml("#F5C518"), 3))
        {
            centro.DashPattern = new float[] { 5.33f, 4f };
            g.DrawLine(centro, 90, 215, 440, 215);
        }

        // Carro que llega a la entrada
        Caja(g, "#F5A623", 112, 194, 100, 44, 16);
        Caja(g, "#1B2430", 126, 201, 18, 30, 5);
        Caja(g, "#D98A0F", 146, 201, 28, 30, 6);
        Caja(g, "#1B2430", 176, 201, 18, 30, 5);
        Caja(g, "#FFE9A8", 115, 199, 5, 10, 2);
        Caja(g, "#FFE9A8", 115, 223, 5, 10, 2);

        // Acera inferior con esquinas redondeadas abajo
        using (GraphicsPath acera = new GraphicsPath())
        {
            acera.AddLine(0, 262, 460, 262);
            acera.AddLine(460, 262, 460, 318);
            acera.AddArc(436, 306, 24, 24, 0, 90);
            acera.AddLine(448, 330, 12, 330);
            acera.AddArc(0, 306, 24, 24, 90, 90);
            acera.CloseFigure();
            Rellenar(g, "#AEB4BC", acera);
        }

        // Barrera de entrada
        Caja(g, "#1F1F1F", 52, 256, 26, 40, 4);
        Caja(g, "#FFD23F", 61, 264, 8, 8, 4);
        Caja(g, "#E24B3B", 59, 176, 12, 20, 0);
        Caja(g, "#FFFFFF", 59, 196, 12, 20, 0);
        Caja(g, "#E24B3B", 59, 216, 12, 20, 0);
        Caja(g, "#FFFFFF", 59, 236, 12, 20, 0);

        // Letrero de estacionamiento
        Caja(g, "#2F80ED", 384, 270, 48, 48, 8);

        using (Font fuente = new Font("Arial", 34f, FontStyle.Bold, GraphicsUnit.Pixel))
        using (StringFormat formato = new StringFormat())
        {
            formato.Alignment = StringAlignment.Center;
            formato.LineAlignment = StringAlignment.Center;
            g.DrawString("E", fuente, Brushes.White, new RectangleF(384, 270, 48, 48), formato);
        }
    }

    // Rectangulo con esquinas redondeadas (radio 0 = esquinas rectas)
    GraphicsPath RutaRedondeada(float x, float y, float ancho, float alto, float radio)
    {
        GraphicsPath ruta = new GraphicsPath();

        if (radio <= 0)
        {
            ruta.AddRectangle(new RectangleF(x, y, ancho, alto));
            return ruta;
        }

        float d = radio * 2;
        ruta.AddArc(x, y, d, d, 180, 90);
        ruta.AddArc(x + ancho - d, y, d, d, 270, 90);
        ruta.AddArc(x + ancho - d, y + alto - d, d, d, 0, 90);
        ruta.AddArc(x, y + alto - d, d, d, 90, 90);
        ruta.CloseFigure();
        return ruta;
    }

    void Rellenar(Graphics g, string color, GraphicsPath ruta)
    {
        using (SolidBrush pincel = new SolidBrush(ColorTranslator.FromHtml(color)))
        {
            g.FillPath(pincel, ruta);
        }
    }

    void Caja(Graphics g, string color, float x, float y, float ancho, float alto, float radio)
    {
        using (GraphicsPath ruta = RutaRedondeada(x, y, ancho, alto, radio))
        {
            Rellenar(g, color, ruta);
        }
    }

    // Luz redonda con borde blanco (los sensores de las plazas)
    void Luz(Graphics g, string color, float cx, float cy)
    {
        using (SolidBrush pincel = new SolidBrush(ColorTranslator.FromHtml(color)))
        using (Pen borde = new Pen(Color.White, 2))
        {
            g.FillEllipse(pincel, cx - 7, cy - 7, 14, 14);
            g.DrawEllipse(borde, cx - 7, cy - 7, 14, 14);
        }
    }

    // Carro visto desde arriba, mirando hacia el fondo de la plaza
    void CocheVertical(Graphics g, float x, string cuerpo, string techo)
    {
        Caja(g, cuerpo, x, 44, 56, 100, 16);
        Caja(g, "#1B2430", x + 6.5f, 62, 43, 20, 5);
        Caja(g, techo, x + 6.5f, 84, 43, 26, 6);
        Caja(g, "#1B2430", x + 6.5f, 112, 43, 16, 5);
        Caja(g, "#FFE9A8", x + 3.5f, 47, 10, 5, 2);
        Caja(g, "#FFE9A8", x + 42.5f, 47, 10, 5, 2);
    }

    void Ingresar_Click(object sender, EventArgs e)
    {
        string usuario = txtUsuario.Text.Trim();

        if (usuario == "")
        {
            lblError.Text = "Escriba el usuario.";
            return;
        }

        string llave = usuario.ToLowerInvariant();

        // Si el usuario esta bloqueado, no se revisa la contrasena
        DateTime bloqueadoHasta;
        if (bloqueos.TryGetValue(llave, out bloqueadoHasta) && DateTime.Now < bloqueadoHasta)
        {
            int segundos = (int)Math.Ceiling((bloqueadoHasta - DateTime.Now).TotalSeconds);
            lblError.Text = "Usuario bloqueado. Intente de nuevo en " + segundos + " s.";
            txtClave.Clear();
            return;
        }

        object rol = BD.Consultar("SELECT Rol FROM Usuarios WHERE Usuario = @p0 COLLATE NOCASE AND Clave = @p1",
                                  usuario, BD.Hash(txtClave.Text));

        if (rol == null)
        {
            int fallidos = 0;
            intentos.TryGetValue(llave, out fallidos);
            fallidos++;

            if (fallidos >= MAX_INTENTOS)
            {
                bloqueos[llave] = DateTime.Now.AddSeconds(SEGUNDOS_BLOQUEO);
                intentos[llave] = 0;
                lblError.Text = MAX_INTENTOS + " intentos fallidos. Bloqueado " + SEGUNDOS_BLOQUEO + " s.";
            }
            else
            {
                intentos[llave] = fallidos;
                lblError.Text = "Usuario o contraseña incorrectos. Intentos restantes: " + (MAX_INTENTOS - fallidos);
            }

            txtClave.Clear();
            return;
        }

        // Login correcto: se limpian los intentos y se toma el nombre tal como esta guardado
        intentos.Remove(llave);
        bloqueos.Remove(llave);

        Usuario = Convert.ToString(BD.Consultar("SELECT Usuario FROM Usuarios WHERE Usuario = @p0 COLLATE NOCASE", usuario));
        Rol = Convert.ToString(rol);
        DialogResult = DialogResult.OK;   // cierra el login
    }
}

// ============================================================
//  Ventana para que cada usuario cambie su propia contrasena
// ============================================================
class FormCambiarClave : Form
{
    string usuario;
    TextBox txtActual;
    TextBox txtNueva;
    TextBox txtConfirmar;

    public FormCambiarClave(string usuario)
    {
        this.usuario = usuario;

        Text = "Cambiar mi contraseña";
        Icon = LogoApp.Crear();
        ClientSize = new Size(320, 250);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(NuevaEtiqueta("Contraseña actual:", 20, 20));
        txtActual = NuevoCuadro(20, 40);
        Controls.Add(txtActual);

        Controls.Add(NuevaEtiqueta("Contraseña nueva (mínimo 4 caracteres):", 20, 72));
        txtNueva = NuevoCuadro(20, 92);
        Controls.Add(txtNueva);

        Controls.Add(NuevaEtiqueta("Confirmar contraseña nueva:", 20, 124));
        txtConfirmar = NuevoCuadro(20, 144);
        Controls.Add(txtConfirmar);

        Button btnGuardar = new Button();
        btnGuardar.Text = "Guardar";
        btnGuardar.Location = new Point(20, 190);
        btnGuardar.Size = new Size(130, 32);
        btnGuardar.Click += Guardar_Click;
        Controls.Add(btnGuardar);

        Button btnCancelar = new Button();
        btnCancelar.Text = "Cancelar";
        btnCancelar.Location = new Point(170, 190);
        btnCancelar.Size = new Size(130, 32);
        btnCancelar.DialogResult = DialogResult.Cancel;
        Controls.Add(btnCancelar);

        AcceptButton = btnGuardar;
        CancelButton = btnCancelar;
    }

    Label NuevaEtiqueta(string texto, int x, int y)
    {
        Label etiqueta = new Label();
        etiqueta.Text = texto;
        etiqueta.Location = new Point(x, y);
        etiqueta.AutoSize = true;
        return etiqueta;
    }

    TextBox NuevoCuadro(int x, int y)
    {
        TextBox cuadro = new TextBox();
        cuadro.Location = new Point(x, y);
        cuadro.Width = 280;
        cuadro.UseSystemPasswordChar = true;
        return cuadro;
    }

    void Guardar_Click(object sender, EventArgs e)
    {
        int correcta = Convert.ToInt32(BD.Consultar(
            "SELECT COUNT(*) FROM Usuarios WHERE Usuario = @p0 AND Clave = @p1",
            usuario, BD.Hash(txtActual.Text)));

        if (correcta == 0)
        {
            MessageBox.Show("La contraseña actual no es correcta.", "Contraseña",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (txtNueva.Text.Length < 4)
        {
            MessageBox.Show("La contraseña nueva debe tener al menos 4 caracteres.", "Contraseña",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (txtNueva.Text != txtConfirmar.Text)
        {
            MessageBox.Show("La confirmación no coincide con la contraseña nueva.", "Contraseña",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        BD.Ejecutar("UPDATE Usuarios SET Clave = @p0 WHERE Usuario = @p1", BD.Hash(txtNueva.Text), usuario);

        MessageBox.Show("Contraseña cambiada correctamente.", "Contraseña",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
        DialogResult = DialogResult.OK;
    }
}

// ============================================================
//  Ventana principal
// ============================================================
class Estacionamiento : Form
{
    const int NUM_PLAZAS = 4;
    const string FORMATO = "yyyy-MM-dd HH:mm:ss";   // formato en que se guardan las horas

    static bool CerrarSesion = false;               // true = volver al login al cerrar

    // ----- Sesion -----
    string usuarioActual;
    bool esAdmin;

    // ----- Comunicacion serial -----
    SerialPort puerto = new SerialPort();
    string bufferSerial = "";

    // ----- Parte superior -----
    Label lblSesion;
    Label lblHora;
    Label lblMensaje;

    // ----- Menu lateral -----
    Panel panelMenu;
    Panel[] secciones;
    Button[] botonesMenu;
    Color colorBarra;
    Color colorTexto;
    Color colorSeleccionFondo;
    Color colorSeleccionTexto;
    Color colorHover;
    Color colorFondo;
    Color colorTextoContenido;
    Color colorBotonBorde;
    Color colorFilaAlterna;
    Color colorTablaSeleccion;
    Color colorLinea;

    // ----- Pestana Menu principal -----
    ComboBox cmbPuertos;
    Button btnConectar;
    Label lblCom;
    Label lblLleno;
    Label[] lblPlazas = new Label[NUM_PLAZAS];
    Label lblLibres;
    Label lblTarifa;
    Label lblDentro;
    Label lblAlerta;
    DataGridView dgvActivos;
    DataTable tablaActivos;

    // ----- Pestana Historial -----
    CheckBox chkFechas;
    DateTimePicker dtpDesde;
    DateTimePicker dtpHasta;
    TextBox txtBuscarId;
    DataGridView dgvHistorial;
    Label lblTotal;
    Label lblResEntraron;
    Label lblResSalieron;
    Label lblResDentro;
    Label lblResLibres;
    Label lblResTotal;
    Label lblResTiempo;
    TextBox txtEntrada;     // solo existen si es administrador
    TextBox txtSalida;

    // ----- Pestana Administracion (solo administrador) -----
    NumericUpDown nudTarifa;
    NumericUpDown nudGracia;
    NumericUpDown nudAlerta;
    NumericUpDown nudAceleracion;
    ComboBox cmbFraccion;
    DateTimePicker dtpHora;
    Label lblEstadoHora;
    CheckBox chkAbrirTicket;
    TextBox txtNuevoUsuario;
    TextBox txtNuevaClave;
    ComboBox cmbRol;
    DataGridView dgvUsuarios;

    // ----- Pestana Maqueta (solo administrador) -----
    CheckBox chkSimulacion;                  // control manual de las plazas
    CheckBox[] chkPlazas = new CheckBox[NUM_PLAZAS];
    bool actualizandoPlazas = false;         // evita eventos al sincronizar los botones de las plazas
    CheckBox chkLecturas;
    TextBox txtLog;

    // ----- Pestana Ingresos (solo administrador) -----
    PictureBox picGrafica;

    // ----- Estado del sistema y reglas de cobro -----
    bool[] ocupadas = new bool[NUM_PLAZAS];   // true = plaza ocupada
    int ultimoLibres = -1;                    // ultimo valor enviado a la pantalla LCD
    bool simulacion = false;                  // true = las plazas se cambian a mano (se ignoran los sensores)
    double tarifa = 50;                       // monto por hora
    double gracia = 0;                        // minutos gratis
    string fraccion = "Hora";                 // "Hora" = por hora completa, "Quince" = cada 15 minutos
    double alertaHoras = 3;                   // horas de cobro para marcar en rojo (0 = sin alerta)
    double aceleracion = 15;                  // minutos de cobro por cada minuto real (15 = 1 hora cobrada en 4 minutos)
    bool abrirTickets = true;                 // abrir el PDF al generarlo
    TimeSpan desfase = TimeSpan.Zero;         // diferencia entre la hora del sistema y la real
    System.Windows.Forms.Timer tmrBarrera = new System.Windows.Forms.Timer();
    System.Windows.Forms.Timer tmrSalida = new System.Windows.Forms.Timer();   // espera 2 s antes de abrir al salir
    System.Windows.Forms.Timer tmrReloj = new System.Windows.Forms.Timer();

    // ============================================================
    //  Construccion de la interfaz
    // ============================================================

    public Estacionamiento(string usuario, bool esAdmin)
    {
        this.usuarioActual = usuario;
        this.esAdmin = esAdmin;

        Text = "Estacionamiento Inteligente";
        Icon = LogoApp.Crear();
        ClientSize = new Size(1150, 700);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        CargarConfiguracion();

        // ---------- Colores del menu lateral: amarillo (usuario) o azul (administrador) ----------
        if (esAdmin)
        {
            colorBarra = Color.FromArgb(31, 95, 191);              // azul
            colorTexto = Color.White;
            colorSeleccionFondo = Color.White;
            colorSeleccionTexto = Color.FromArgb(31, 95, 191);
            colorHover = Color.FromArgb(60, 125, 215);
            colorFondo = Color.FromArgb(234, 241, 251);            // azul muy claro
            colorTextoContenido = Color.FromArgb(20, 35, 60);
            colorBotonBorde = Color.FromArgb(20, 60, 130);
            colorFilaAlterna = Color.FromArgb(221, 233, 250);
            colorTablaSeleccion = Color.FromArgb(20, 60, 130);
            colorLinea = Color.FromArgb(190, 207, 235);
        }
        else
        {
            colorBarra = Color.FromArgb(255, 210, 63);             // amarillo
            colorTexto = Color.FromArgb(31, 31, 31);
            colorSeleccionFondo = Color.FromArgb(31, 31, 31);
            colorSeleccionTexto = Color.White;
            colorHover = Color.FromArgb(255, 226, 130);
            colorFondo = Color.FromArgb(255, 250, 230);            // crema amarillo claro
            colorTextoContenido = Color.FromArgb(31, 31, 31);
            colorBotonBorde = Color.FromArgb(31, 31, 31);
            colorFilaAlterna = Color.FromArgb(255, 244, 204);
            colorTablaSeleccion = Color.FromArgb(31, 31, 31);
            colorLinea = Color.FromArgb(235, 220, 150);
        }

        // El fondo y el color del texto de la ventana siguen el tema del rol
        BackColor = colorFondo;
        ForeColor = colorTextoContenido;

        // ---------- Parte superior: usuario y hora ----------
        string textoRol = "Usuario";
        if (esAdmin)
        {
            textoRol = "Administrador";
        }

        lblSesion = NuevaEtiqueta("Sesión: " + usuario + " (" + textoRol + ")", 220, 14);
        lblSesion.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        Controls.Add(lblSesion);

        lblHora = NuevaEtiqueta("", 550, 14);
        lblHora.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        Controls.Add(lblHora);

        // ---------- Menu lateral: las opciones van en filas a la izquierda ----------
        panelMenu = new Panel();
        panelMenu.Location = new Point(0, 0);
        panelMenu.Size = new Size(210, 700);
        panelMenu.BackColor = colorBarra;
        Controls.Add(panelMenu);

        // Arriba: cambiar contrasena
        panelMenu.Controls.Add(BotonBarra("Cambiar contraseña", 15, 20, MiClave_Click));

        string[] nombres;
        if (esAdmin)
        {
            nombres = new string[] { "Menú principal", "Historial", "Administración", "Maqueta", "Ingresos" };
        }
        else
        {
            nombres = new string[] { "Menú principal", "Historial", "Maqueta" };
        }

        secciones = new Panel[nombres.Length];
        botonesMenu = new Button[nombres.Length];

        for (int i = 0; i < nombres.Length; i++)
        {
            // Cada opcion tiene su seccion a la derecha; solo una se ve a la vez
            secciones[i] = new Panel();
            secciones[i].Location = new Point(220, 44);
            secciones[i].Size = new Size(920, 625);
            secciones[i].BackColor = colorFondo;
            secciones[i].ForeColor = colorTextoContenido;
            secciones[i].Visible = false;
            Controls.Add(secciones[i]);

            botonesMenu[i] = BotonMenu(nombres[i], 90 + i * 50);
            panelMenu.Controls.Add(botonesMenu[i]);
        }

        ConstruirPrincipal(secciones[0]);
        ConstruirHistorial(secciones[1]);

        if (esAdmin)
        {
            ConstruirAdministracion(secciones[2]);
            ConstruirMaqueta(secciones[3]);
            ConstruirIngresos(secciones[4]);
        }
        else
        {
            ConstruirMaqueta(secciones[2]);
        }

        // Botones y tablas de cada seccion toman los colores del tema
        for (int i = 0; i < secciones.Length; i++)
        {
            AplicarTema(secciones[i]);
        }

        // Abajo: cerrar sesion
        panelMenu.Controls.Add(BotonBarra("Cerrar sesión", 15, 640, CerrarSesion_Click));

        lblMensaje = NuevaEtiqueta("", 220, 676);
        lblMensaje.ForeColor = colorTextoContenido;
        Controls.Add(lblMensaje);

        MostrarSeccion(0);

        // ---------- Temporizadores y puerto serial ----------
        tmrBarrera.Interval = 4000;          // la barrera se cierra a los 4 segundos
        tmrBarrera.Tick += Barrera_Tick;

        tmrSalida.Interval = 2000;           // la barrera se abre 2 segundos despues de registrar la salida
        tmrSalida.Tick += Salida_Tick;

        tmrReloj.Interval = 1000;            // se actualiza cada segundo
        tmrReloj.Tick += Reloj_Tick;
        tmrReloj.Start();

        puerto.BaudRate = 9600;
        puerto.NewLine = "\n";
        puerto.DataReceived += Puerto_DataReceived;

        // ---------- Datos iniciales ----------
        CargarPuertos();
        RefrescarPlazas();
        ActualizarTextoTarifa();
        CargarActivos();
        CargarHistorial();
        ActualizarHora();
    }

    // Pinta los botones y las tablas de una seccion con los colores del tema
    void AplicarTema(Control padre)
    {
        foreach (Control control in padre.Controls)
        {
            if (control is Button)
            {
                EstilizarBoton((Button)control);
            }
            else if (control is DataGridView)
            {
                EstilizarTabla((DataGridView)control);
            }

            if (control.HasChildren)
            {
                AplicarTema(control);
            }
        }
    }

    void EstilizarBoton(Button boton)
    {
        boton.FlatStyle = FlatStyle.Flat;
        boton.FlatAppearance.BorderSize = 2;
        boton.FlatAppearance.BorderColor = colorBotonBorde;
        boton.FlatAppearance.MouseOverBackColor = colorHover;
        boton.BackColor = colorBarra;
        boton.ForeColor = colorTexto;
        boton.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        boton.Cursor = Cursors.Hand;
    }

    void EstilizarTabla(DataGridView tabla)
    {
        tabla.EnableHeadersVisualStyles = false;
        tabla.BackgroundColor = colorFondo;
        tabla.BorderStyle = BorderStyle.FixedSingle;
        tabla.GridColor = colorLinea;

        tabla.ColumnHeadersDefaultCellStyle.BackColor = colorBarra;
        tabla.ColumnHeadersDefaultCellStyle.ForeColor = colorTexto;
        tabla.ColumnHeadersDefaultCellStyle.SelectionBackColor = colorBarra;
        tabla.ColumnHeadersDefaultCellStyle.SelectionForeColor = colorTexto;
        tabla.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9, FontStyle.Bold);

        tabla.DefaultCellStyle.BackColor = Color.White;
        tabla.DefaultCellStyle.ForeColor = Color.FromArgb(31, 31, 31);
        tabla.DefaultCellStyle.SelectionBackColor = colorTablaSeleccion;
        tabla.DefaultCellStyle.SelectionForeColor = Color.White;
        tabla.AlternatingRowsDefaultCellStyle.BackColor = colorFilaAlterna;
    }

    // Boton de una fila del menu lateral
    Button BotonMenu(string texto, int y)
    {
        Button boton = new Button();
        boton.Text = texto;
        boton.Location = new Point(0, y);
        boton.Size = new Size(210, 46);
        boton.FlatStyle = FlatStyle.Flat;
        boton.FlatAppearance.BorderSize = 0;
        boton.Font = new Font("Segoe UI", 11, FontStyle.Bold);
        boton.TextAlign = ContentAlignment.MiddleLeft;
        boton.Padding = new Padding(20, 0, 0, 0);
        boton.Cursor = Cursors.Hand;
        boton.BackColor = colorBarra;
        boton.ForeColor = colorTexto;
        boton.FlatAppearance.MouseOverBackColor = colorHover;
        boton.Click += Menu_Click;
        return boton;
    }

    // Boton con borde para "Cambiar contrasena" y "Cerrar sesion"
    Button BotonBarra(string texto, int x, int y, EventHandler accion)
    {
        Button boton = new Button();
        boton.Text = texto;
        boton.Location = new Point(x, y);
        boton.Size = new Size(180, 40);
        boton.FlatStyle = FlatStyle.Flat;
        boton.FlatAppearance.BorderSize = 2;
        boton.FlatAppearance.BorderColor = colorTexto;
        boton.FlatAppearance.MouseOverBackColor = colorHover;
        boton.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        boton.Cursor = Cursors.Hand;
        boton.BackColor = colorBarra;
        boton.ForeColor = colorTexto;
        boton.Click += accion;
        return boton;
    }

    void Menu_Click(object sender, EventArgs e)
    {
        int indice = Array.IndexOf(botonesMenu, (Button)sender);

        if (indice >= 0)
        {
            MostrarSeccion(indice);
        }
    }

    // Muestra una seccion y resalta su fila en el menu
    void MostrarSeccion(int indice)
    {
        for (int i = 0; i < secciones.Length; i++)
        {
            bool activa = (i == indice);
            secciones[i].Visible = activa;

            if (activa)
            {
                botonesMenu[i].BackColor = colorSeleccionFondo;
                botonesMenu[i].ForeColor = colorSeleccionTexto;
                botonesMenu[i].FlatAppearance.MouseOverBackColor = colorSeleccionFondo;
            }
            else
            {
                botonesMenu[i].BackColor = colorBarra;
                botonesMenu[i].ForeColor = colorTexto;
                botonesMenu[i].FlatAppearance.MouseOverBackColor = colorHover;
            }
        }
    }

    // ---------- Pestana: Menu principal ----------
    void ConstruirPrincipal(Panel pagina)
    {
        // Conexion con el Arduino
        pagina.Controls.Add(NuevaEtiqueta("Puerto COM:", 10, 15));

        cmbPuertos = new ComboBox();
        cmbPuertos.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbPuertos.Location = new Point(95, 11);
        cmbPuertos.Width = 90;
        cmbPuertos.DropDown += Puertos_DropDown;
        pagina.Controls.Add(cmbPuertos);

        btnConectar = NuevoBoton("Conectar", 195, 9, 100, 28, Conectar_Click);
        pagina.Controls.Add(btnConectar);

        lblCom = NuevaEtiqueta("Desconectado", 305, 15);
        lblCom.ForeColor = Color.FromArgb(180, 0, 0);
        pagina.Controls.Add(lblCom);

        // Cartel de estacionamiento lleno (solo se ve cuando no hay plazas libres)
        lblLleno = new Label();
        lblLleno.Text = "ESTACIONAMIENTO LLENO";
        lblLleno.Font = new Font("Segoe UI", 12, FontStyle.Bold);
        lblLleno.ForeColor = Color.White;
        lblLleno.BackColor = Color.Red;
        lblLleno.TextAlign = ContentAlignment.MiddleCenter;
        lblLleno.Location = new Point(500, 6);
        lblLleno.Size = new Size(400, 32);
        lblLleno.Visible = false;
        pagina.Controls.Add(lblLleno);

        // Ocupacion de plazas
        GroupBox gbPlazas = new GroupBox();
        gbPlazas.Text = "Ocupación de plazas";
        gbPlazas.Location = new Point(10, 45);
        gbPlazas.Size = new Size(430, 130);

        for (int i = 0; i < NUM_PLAZAS; i++)
        {
            lblPlazas[i] = new Label();
            lblPlazas[i].Location = new Point(10 + i * 105, 25);
            lblPlazas[i].Size = new Size(95, 65);
            lblPlazas[i].TextAlign = ContentAlignment.MiddleCenter;
            lblPlazas[i].BorderStyle = BorderStyle.FixedSingle;
            lblPlazas[i].Font = new Font("Segoe UI", 10, FontStyle.Bold);
            lblPlazas[i].ForeColor = Color.Black;
            gbPlazas.Controls.Add(lblPlazas[i]);
        }

        lblLibres = NuevaEtiqueta("", 10, 100);
        lblLibres.Font = new Font("Segoe UI", 11, FontStyle.Bold);
        gbPlazas.Controls.Add(lblLibres);
        pagina.Controls.Add(gbPlazas);

        // Entradas y salidas
        GroupBox gbRegistro = new GroupBox();
        gbRegistro.Text = "Registro de vehículos";
        gbRegistro.Location = new Point(450, 45);
        gbRegistro.Size = new Size(450, 130);

        lblTarifa = NuevaEtiqueta("", 10, 28);
        lblTarifa.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        gbRegistro.Controls.Add(lblTarifa);

        gbRegistro.Controls.Add(NuevoBoton("Registrar entrada", 10, 60, 200, 35, RegistrarEntrada_Click));
        gbRegistro.Controls.Add(NuevoBoton("Registrar salida", 225, 60, 200, 35, RegistrarSalida_Click));

        Label lblAyuda = NuevaEtiqueta("Para la salida, seleccione primero el vehículo en la tabla.", 10, 103);
        lblAyuda.ForeColor = Color.FromArgb(90, 90, 90);
        gbRegistro.Controls.Add(lblAyuda);
        pagina.Controls.Add(gbRegistro);

        // Vehiculos dentro, en tiempo real
        Label lblTitulo = NuevaEtiqueta("Vehículos dentro (se actualiza en tiempo real)", 10, 187);
        lblTitulo.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        pagina.Controls.Add(lblTitulo);

        lblDentro = NuevaEtiqueta("", 700, 189);
        pagina.Controls.Add(lblDentro);

        dgvActivos = NuevaTabla(10, 212, 890, 335);
        pagina.Controls.Add(dgvActivos);

        lblAlerta = NuevaEtiqueta("", 10, 555);
        lblAlerta.ForeColor = Color.Firebrick;
        pagina.Controls.Add(lblAlerta);
    }

    // ---------- Pestana: Historial ----------
    void ConstruirHistorial(Panel pagina)
    {
        // Filtros
        pagina.Controls.Add(NuevaEtiqueta("Desde:", 10, 14));
        dtpDesde = new DateTimePicker();
        dtpDesde.Format = DateTimePickerFormat.Short;
        dtpDesde.Location = new Point(55, 10);
        dtpDesde.Width = 110;
        dtpDesde.Value = DateTime.Today.AddDays(-7);
        pagina.Controls.Add(dtpDesde);

        pagina.Controls.Add(NuevaEtiqueta("Hasta:", 180, 14));
        dtpHasta = new DateTimePicker();
        dtpHasta.Format = DateTimePickerFormat.Short;
        dtpHasta.Location = new Point(225, 10);
        dtpHasta.Width = 110;
        dtpHasta.Value = DateTime.Today;
        pagina.Controls.Add(dtpHasta);

        chkFechas = new CheckBox();
        chkFechas.Text = "Filtrar por fechas";
        chkFechas.AutoSize = true;
        chkFechas.Location = new Point(345, 13);
        chkFechas.CheckedChanged += Filtrar_Click;
        pagina.Controls.Add(chkFechas);

        pagina.Controls.Add(NuevaEtiqueta("ID:", 480, 14));
        txtBuscarId = new TextBox();
        txtBuscarId.Location = new Point(505, 10);
        txtBuscarId.Width = 60;
        pagina.Controls.Add(txtBuscarId);

        pagina.Controls.Add(NuevoBoton("Aplicar filtros", 575, 8, 110, 28, Filtrar_Click));
        pagina.Controls.Add(NuevoBoton("Quitar filtros", 695, 8, 110, 28, QuitarFiltros_Click));

        // Resumen del dia
        GroupBox gbResumen = new GroupBox();
        gbResumen.Text = "Resumen del día";
        gbResumen.Location = new Point(10, 45);
        gbResumen.Size = new Size(890, 95);

        lblResEntraron = NuevaEtiqueta("", 10, 28);
        lblResSalieron = NuevaEtiqueta("", 300, 28);
        lblResDentro = NuevaEtiqueta("", 590, 28);
        lblResLibres = NuevaEtiqueta("", 10, 60);
        lblResTotal = NuevaEtiqueta("", 300, 60);
        lblResTiempo = NuevaEtiqueta("", 590, 60);

        gbResumen.Controls.Add(lblResEntraron);
        gbResumen.Controls.Add(lblResSalieron);
        gbResumen.Controls.Add(lblResDentro);
        gbResumen.Controls.Add(lblResLibres);
        gbResumen.Controls.Add(lblResTotal);
        gbResumen.Controls.Add(lblResTiempo);
        pagina.Controls.Add(gbResumen);

        lblTotal = NuevaEtiqueta("", 10, 148);
        lblTotal.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        pagina.Controls.Add(lblTotal);

        if (esAdmin)
        {
            // El administrador ve la tabla mas corta para dejar espacio al panel de edicion
            dgvHistorial = NuevaTabla(10, 170, 890, 205);
            pagina.Controls.Add(dgvHistorial);

            pagina.Controls.Add(NuevoBoton("Ticket PDF del registro", 10, 382, 180, 28, TicketSeleccionado_Click));
            pagina.Controls.Add(NuevoBoton("Exportar a CSV", 200, 382, 140, 28, ExportarCsv_Click));

            GroupBox gbEditar = new GroupBox();
            gbEditar.Text = "Modificar o eliminar el registro seleccionado";
            gbEditar.Location = new Point(10, 418);
            gbEditar.Size = new Size(890, 90);

            gbEditar.Controls.Add(NuevaEtiqueta("Hora de entrada:", 10, 30));
            txtEntrada = new TextBox();
            txtEntrada.Location = new Point(115, 26);
            txtEntrada.Width = 150;
            gbEditar.Controls.Add(txtEntrada);

            gbEditar.Controls.Add(NuevaEtiqueta("Hora de salida:", 285, 30));
            txtSalida = new TextBox();
            txtSalida.Location = new Point(380, 26);
            txtSalida.Width = 150;
            gbEditar.Controls.Add(txtSalida);

            gbEditar.Controls.Add(NuevoBoton("Modificar", 545, 22, 100, 30, Modificar_Click));
            gbEditar.Controls.Add(NuevoBoton("Eliminar", 655, 22, 100, 30, Eliminar_Click));

            Label lblFormato = NuevaEtiqueta("Formato de las horas: aaaa-MM-dd HH:mm:ss  (deje la salida vacía si el vehículo sigue dentro)", 10, 62);
            lblFormato.ForeColor = Color.FromArgb(90, 90, 90);
            gbEditar.Controls.Add(lblFormato);
            pagina.Controls.Add(gbEditar);

            dgvHistorial.SelectionChanged += Historial_SelectionChanged;
        }
        else
        {
            dgvHistorial = NuevaTabla(10, 170, 890, 330);
            pagina.Controls.Add(dgvHistorial);

            pagina.Controls.Add(NuevoBoton("Ticket PDF del registro", 10, 507, 180, 28, TicketSeleccionado_Click));
        }
    }

    // ---------- Pestana: Administracion (solo administrador) ----------
    void ConstruirAdministracion(Panel pagina)
    {
        // ----- Tarifa y reglas de cobro -----
        GroupBox gbTarifa = new GroupBox();
        gbTarifa.Text = "Tarifa y reglas de cobro";
        gbTarifa.Location = new Point(10, 10);
        gbTarifa.Size = new Size(480, 252);

        gbTarifa.Controls.Add(NuevaEtiqueta("Tarifa por hora (RD$):", 10, 32));
        nudTarifa = NuevoNumerico(200, 28, 2, 1, 100000, 5);
        nudTarifa.Value = EnRango(nudTarifa, tarifa);
        gbTarifa.Controls.Add(nudTarifa);

        gbTarifa.Controls.Add(NuevaEtiqueta("Minutos de gracia (gratis):", 10, 64));
        nudGracia = NuevoNumerico(200, 60, 0, 0, 180, 5);
        nudGracia.Value = EnRango(nudGracia, gracia);
        gbTarifa.Controls.Add(nudGracia);

        gbTarifa.Controls.Add(NuevaEtiqueta("Forma de cobro:", 10, 96));
        cmbFraccion = new ComboBox();
        cmbFraccion.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbFraccion.Items.Add("Por hora completa");
        cmbFraccion.Items.Add("Cada 15 minutos");
        if (fraccion == "Quince")
        {
            cmbFraccion.SelectedIndex = 1;
        }
        else
        {
            cmbFraccion.SelectedIndex = 0;
        }
        cmbFraccion.Location = new Point(200, 92);
        cmbFraccion.Width = 200;
        gbTarifa.Controls.Add(cmbFraccion);

        gbTarifa.Controls.Add(NuevaEtiqueta("Alerta tras (horas, 0 = sin alerta):", 10, 128));
        nudAlerta = NuevoNumerico(200, 124, 1, 0, 72, 0.5m);
        nudAlerta.Value = EnRango(nudAlerta, alertaHoras);
        gbTarifa.Controls.Add(nudAlerta);

        gbTarifa.Controls.Add(NuevaEtiqueta("Velocidad del cobro (x):", 10, 160));
        nudAceleracion = NuevoNumerico(200, 156, 0, 1, 60, 1);
        nudAceleracion.Value = EnRango(nudAceleracion, aceleracion);
        gbTarifa.Controls.Add(nudAceleracion);

        Label lblAyudaVelocidad = NuevaEtiqueta("1 = tiempo real. Con 15: 1 minuto real cuenta como 15 minutos de cobro.", 10, 186);
        lblAyudaVelocidad.ForeColor = Color.FromArgb(90, 90, 90);
        gbTarifa.Controls.Add(lblAyudaVelocidad);

        gbTarifa.Controls.Add(NuevoBoton("Guardar reglas de cobro", 10, 214, 180, 28, GuardarReglas_Click));
        pagina.Controls.Add(gbTarifa);

        // ----- Hora actual del sistema -----
        GroupBox gbHora = new GroupBox();
        gbHora.Text = "Hora actual del sistema";
        gbHora.Location = new Point(10, 272);
        gbHora.Size = new Size(480, 150);

        Label lblExplica = NuevaEtiqueta("Esta hora se usa en las entradas, las salidas y el cálculo del monto.", 10, 25);
        lblExplica.ForeColor = Color.FromArgb(90, 90, 90);
        gbHora.Controls.Add(lblExplica);

        dtpHora = new DateTimePicker();
        dtpHora.Format = DateTimePickerFormat.Custom;
        dtpHora.CustomFormat = "yyyy-MM-dd HH:mm:ss";
        dtpHora.Location = new Point(10, 52);
        dtpHora.Width = 250;
        dtpHora.Value = DateTime.Now;
        gbHora.Controls.Add(dtpHora);

        gbHora.Controls.Add(NuevoBoton("Aplicar hora", 10, 88, 140, 32, AplicarHora_Click));
        gbHora.Controls.Add(NuevoBoton("Usar hora real", 160, 88, 140, 32, HoraReal_Click));

        lblEstadoHora = NuevaEtiqueta("Usando la hora real del equipo.", 10, 126);
        gbHora.Controls.Add(lblEstadoHora);
        pagina.Controls.Add(gbHora);

        // ----- Tickets y respaldo -----
        GroupBox gbHerramientas = new GroupBox();
        gbHerramientas.Text = "Tickets y respaldo";
        gbHerramientas.Location = new Point(10, 432);
        gbHerramientas.Size = new Size(480, 125);

        chkAbrirTicket = new CheckBox();
        chkAbrirTicket.Text = "Abrir el ticket PDF automáticamente al generarlo";
        chkAbrirTicket.AutoSize = true;
        chkAbrirTicket.Checked = abrirTickets;
        chkAbrirTicket.Location = new Point(10, 25);
        chkAbrirTicket.CheckedChanged += AbrirTicket_CheckedChanged;
        gbHerramientas.Controls.Add(chkAbrirTicket);

        gbHerramientas.Controls.Add(NuevoBoton("Abrir carpeta de tickets", 10, 60, 210, 32, CarpetaTickets_Click));
        gbHerramientas.Controls.Add(NuevoBoton("Respaldar base de datos", 230, 60, 210, 32, Respaldo_Click));
        pagina.Controls.Add(gbHerramientas);

        // ----- Usuarios del sistema -----
        GroupBox gbUsuarios = new GroupBox();
        gbUsuarios.Text = "Usuarios del sistema";
        gbUsuarios.Location = new Point(500, 10);
        gbUsuarios.Size = new Size(400, 395);

        gbUsuarios.Controls.Add(NuevaEtiqueta("Usuario:", 10, 30));
        txtNuevoUsuario = new TextBox();
        txtNuevoUsuario.Location = new Point(110, 26);
        txtNuevoUsuario.Width = 170;
        gbUsuarios.Controls.Add(txtNuevoUsuario);

        gbUsuarios.Controls.Add(NuevaEtiqueta("Contraseña:", 10, 62));
        txtNuevaClave = new TextBox();
        txtNuevaClave.Location = new Point(110, 58);
        txtNuevaClave.Width = 170;
        txtNuevaClave.UseSystemPasswordChar = true;
        gbUsuarios.Controls.Add(txtNuevaClave);

        gbUsuarios.Controls.Add(NuevaEtiqueta("Rol:", 10, 94));
        cmbRol = new ComboBox();
        cmbRol.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbRol.Items.Add("Usuario");
        cmbRol.Items.Add("Administrador");
        cmbRol.SelectedIndex = 0;
        cmbRol.Location = new Point(110, 90);
        cmbRol.Width = 170;
        gbUsuarios.Controls.Add(cmbRol);

        gbUsuarios.Controls.Add(NuevoBoton("Agregar usuario", 10, 125, 150, 32, AgregarUsuario_Click));

        Label lblAyudaUsuarios = NuevaEtiqueta("Seleccione un usuario de la lista para eliminarlo,\ncambiar su contraseña (escriba la nueva arriba)\no cambiar su rol (elíjalo arriba).", 10, 165);
        lblAyudaUsuarios.ForeColor = Color.FromArgb(90, 90, 90);
        gbUsuarios.Controls.Add(lblAyudaUsuarios);

        dgvUsuarios = NuevaTabla(10, 225, 380, 120);
        gbUsuarios.Controls.Add(dgvUsuarios);

        gbUsuarios.Controls.Add(NuevoBoton("Eliminar", 10, 355, 110, 30, EliminarUsuario_Click));
        gbUsuarios.Controls.Add(NuevoBoton("Cambiar contraseña", 125, 355, 140, 30, CambiarClaveUsuario_Click));
        gbUsuarios.Controls.Add(NuevoBoton("Cambiar rol", 270, 355, 110, 30, CambiarRol_Click));
        pagina.Controls.Add(gbUsuarios);

        CargarUsuarios();
    }

    // ---------- Pestana: Maqueta ----------
    // El administrador ve todo. El usuario comun solo tiene el accionamiento manual de la barrera.
    void ConstruirMaqueta(Panel pagina)
    {
        // ----- Barrera (administrador y usuario comun) -----
        GroupBox gbBarrera = new GroupBox();
        gbBarrera.Text = "Barrera de entrada (manual)";
        gbBarrera.Location = new Point(10, 10);
        gbBarrera.Size = new Size(300, 80);
        gbBarrera.Controls.Add(NuevoBoton("Abrir barrera", 10, 28, 130, 32, AbrirBarrera_Click));
        gbBarrera.Controls.Add(NuevoBoton("Cerrar barrera", 150, 28, 130, 32, CerrarBarrera_Click));
        pagina.Controls.Add(gbBarrera);

        if (!esAdmin)
        {
            Label lblSoloBarrera = NuevaEtiqueta("Con su usuario solo puede abrir y cerrar la barrera manualmente.", 10, 100);
            lblSoloBarrera.ForeColor = Color.FromArgb(90, 90, 90);
            pagina.Controls.Add(lblSoloBarrera);
            return;
        }

        // ----- Boton de entrada (solo administrador) -----
        GroupBox gbEntrada = new GroupBox();
        gbEntrada.Text = "Botón de entrada";
        gbEntrada.Location = new Point(320, 10);
        gbEntrada.Size = new Size(300, 80);
        gbEntrada.Controls.Add(NuevoBoton("Simular botón de entrada", 10, 28, 280, 32, SimularEntrada_Click));
        pagina.Controls.Add(gbEntrada);

        Label lblAyudaEntrada = NuevaEtiqueta("El pulsador de la maqueta envía ENTRADA: registra el vehículo, genera el ticket y abre la barrera.", 630, 22);
        lblAyudaEntrada.AutoSize = false;
        lblAyudaEntrada.Size = new Size(270, 60);
        lblAyudaEntrada.ForeColor = Color.FromArgb(90, 90, 90);
        pagina.Controls.Add(lblAyudaEntrada);

        // ----- Plazas disponibles, a mano (solo administrador) -----
        GroupBox gbPlazasManual = new GroupBox();
        gbPlazasManual.Text = "Plazas disponibles (manual)";
        gbPlazasManual.Location = new Point(10, 100);
        gbPlazasManual.Size = new Size(890, 115);

        chkSimulacion = new CheckBox();
        chkSimulacion.Text = "Control manual: ignorar los sensores de las plazas";
        chkSimulacion.AutoSize = true;
        chkSimulacion.Location = new Point(10, 22);
        chkSimulacion.CheckedChanged += Simulacion_CheckedChanged;
        gbPlazasManual.Controls.Add(chkSimulacion);

        Label lblAyudaPlazas = NuevaEtiqueta("Presione una plaza para cambiar su estado.", 470, 24);
        lblAyudaPlazas.ForeColor = Color.FromArgb(90, 90, 90);
        gbPlazasManual.Controls.Add(lblAyudaPlazas);

        for (int i = 0; i < NUM_PLAZAS; i++)
        {
            chkPlazas[i] = new CheckBox();
            chkPlazas[i].Appearance = Appearance.Button;     // se ve como boton que queda presionado
            chkPlazas[i].TextAlign = ContentAlignment.MiddleCenter;
            chkPlazas[i].FlatStyle = FlatStyle.Flat;
            chkPlazas[i].FlatAppearance.BorderSize = 2;
            chkPlazas[i].FlatAppearance.BorderColor = colorBotonBorde;
            chkPlazas[i].FlatAppearance.CheckedBackColor = Color.IndianRed;
            chkPlazas[i].BackColor = Color.LightGreen;
            chkPlazas[i].ForeColor = Color.Black;
            chkPlazas[i].Font = new Font("Segoe UI", 10, FontStyle.Bold);
            chkPlazas[i].Text = "Plaza " + (i + 1) + "\nLIBRE";
            chkPlazas[i].Location = new Point(10 + i * 120, 55);
            chkPlazas[i].Size = new Size(110, 48);
            chkPlazas[i].Cursor = Cursors.Hand;
            chkPlazas[i].CheckedChanged += PlazaManual_CheckedChanged;
            gbPlazasManual.Controls.Add(chkPlazas[i]);
        }

        pagina.Controls.Add(gbPlazasManual);

        // ----- Registro de eventos serial (solo administrador) -----
        GroupBox gbLog = new GroupBox();
        gbLog.Text = "Registro de eventos serial";
        gbLog.Location = new Point(10, 225);
        gbLog.Size = new Size(890, 315);

        chkLecturas = new CheckBox();
        chkLecturas.Text = "Mostrar también las lecturas de las plazas (P1:0,P2:1,...)";
        chkLecturas.AutoSize = true;
        chkLecturas.Location = new Point(10, 25);
        gbLog.Controls.Add(chkLecturas);

        gbLog.Controls.Add(NuevoBoton("Limpiar", 770, 20, 100, 28, LimpiarLog_Click));

        txtLog = new TextBox();
        txtLog.Multiline = true;
        txtLog.ReadOnly = true;
        txtLog.ScrollBars = ScrollBars.Vertical;
        txtLog.WordWrap = false;
        txtLog.Font = new Font("Consolas", 9);
        txtLog.BackColor = Color.White;
        txtLog.Location = new Point(10, 55);
        txtLog.Size = new Size(870, 250);
        gbLog.Controls.Add(txtLog);
        pagina.Controls.Add(gbLog);
    }

    // ---------- Pestana: Ingresos (solo administrador) ----------
    void ConstruirIngresos(Panel pagina)
    {
        pagina.Controls.Add(NuevoBoton("Actualizar gráfica", 10, 10, 150, 30, ActualizarGrafica_Click));

        picGrafica = new PictureBox();
        picGrafica.Location = new Point(10, 50);
        picGrafica.Size = new Size(890, 500);
        picGrafica.BorderStyle = BorderStyle.FixedSingle;
        pagina.Controls.Add(picGrafica);
    }

    // Crea una etiqueta lista para agregar a la ventana o a un grupo
    Label NuevaEtiqueta(string texto, int x, int y)
    {
        Label etiqueta = new Label();
        etiqueta.Text = texto;
        etiqueta.Location = new Point(x, y);
        etiqueta.AutoSize = true;
        return etiqueta;
    }

    // Crea un boton con su evento Click
    Button NuevoBoton(string texto, int x, int y, int ancho, int alto, EventHandler accion)
    {
        Button boton = new Button();
        boton.Text = texto;
        boton.Location = new Point(x, y);
        boton.Size = new Size(ancho, alto);
        boton.Click += accion;
        return boton;
    }

    // Crea una tabla de solo lectura
    DataGridView NuevaTabla(int x, int y, int ancho, int alto)
    {
        DataGridView tabla = new DataGridView();
        tabla.Location = new Point(x, y);
        tabla.Size = new Size(ancho, alto);
        tabla.ReadOnly = true;
        tabla.AllowUserToAddRows = false;
        tabla.AllowUserToDeleteRows = false;
        tabla.MultiSelect = false;
        tabla.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        tabla.RowHeadersVisible = false;
        tabla.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        return tabla;
    }

    // Crea un cuadro numerico con sus limites
    NumericUpDown NuevoNumerico(int x, int y, int decimales, decimal minimo, decimal maximo, decimal incremento)
    {
        NumericUpDown cuadro = new NumericUpDown();
        cuadro.DecimalPlaces = decimales;
        cuadro.Minimum = minimo;
        cuadro.Maximum = maximo;
        cuadro.Increment = incremento;
        cuadro.Location = new Point(x, y);
        cuadro.Width = 100;
        return cuadro;
    }

    // Evita errores si el valor guardado queda fuera de los limites del cuadro
    decimal EnRango(NumericUpDown cuadro, double valor)
    {
        decimal resultado = (decimal)valor;

        if (resultado < cuadro.Minimum)
        {
            resultado = cuadro.Minimum;
        }
        if (resultado > cuadro.Maximum)
        {
            resultado = cuadro.Maximum;
        }

        return resultado;
    }

    // ============================================================
    //  Configuracion, hora del sistema y reglas de cobro
    // ============================================================

    double LeerDouble(string texto, double porDefecto)
    {
        double valor;
        if (double.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out valor))
        {
            return valor;
        }
        return porDefecto;
    }

    // Lee de la base de datos las reglas de cobro guardadas
    void CargarConfiguracion()
    {
        tarifa = LeerDouble(BD.Config("Tarifa"), 50);
        gracia = LeerDouble(BD.Config("Gracia"), 0);
        alertaHoras = LeerDouble(BD.Config("AlertaHoras"), 3);
        aceleracion = LeerDouble(BD.Config("Aceleracion"), 15);

        if (aceleracion < 1)
        {
            aceleracion = 1;
        }

        fraccion = BD.Config("Fraccion");
        if (fraccion != "Quince")
        {
            fraccion = "Hora";
        }

        abrirTickets = (BD.Config("AbrirTickets") != "0");
    }

    // Hora actual del sistema: la real mas la diferencia que haya fijado el administrador
    DateTime Ahora()
    {
        return DateTime.Now + desfase;
    }

    void ActualizarHora()
    {
        lblHora.Text = "Hora del sistema: " + Ahora().ToString(FORMATO, CultureInfo.InvariantCulture);
    }

    // Cada segundo: se actualiza la hora y los montos de los vehiculos que estan dentro
    void Reloj_Tick(object sender, EventArgs e)
    {
        ActualizarHora();
        ActualizarMontosActivos();
    }

    void ActualizarTextoTarifa()
    {
        string cobro = "por hora";
        if (fraccion == "Quince")
        {
            cobro = "cada 15 min";
        }

        lblTarifa.Text = "Tarifa: RD$" + tarifa.ToString("N2") + "/hora  |  Gracia: " + (int)gracia +
                         " min  |  Cobro: " + cobro;

        if (aceleracion > 1)
        {
            lblTarifa.Text = lblTarifa.Text + "  |  x" + (int)aceleracion;
        }

        if (alertaHoras > 0)
        {
            lblAlerta.Text = "Las filas en rojo llevan más de " + alertaHoras + " hora(s) de cobro.";
        }
        else
        {
            lblAlerta.Text = "";
        }
    }

    void GuardarReglas_Click(object sender, EventArgs e)
    {
        tarifa = (double)nudTarifa.Value;
        gracia = (double)nudGracia.Value;
        alertaHoras = (double)nudAlerta.Value;
        aceleracion = (double)nudAceleracion.Value;

        if (cmbFraccion.SelectedIndex == 1)
        {
            fraccion = "Quince";
        }
        else
        {
            fraccion = "Hora";
        }

        BD.GuardarConfig("Tarifa", tarifa.ToString(CultureInfo.InvariantCulture));
        BD.GuardarConfig("Gracia", gracia.ToString(CultureInfo.InvariantCulture));
        BD.GuardarConfig("AlertaHoras", alertaHoras.ToString(CultureInfo.InvariantCulture));
        BD.GuardarConfig("Aceleracion", aceleracion.ToString(CultureInfo.InvariantCulture));
        BD.GuardarConfig("Fraccion", fraccion);

        ActualizarTextoTarifa();
        ActualizarMontosActivos();
        lblMensaje.Text = "Reglas de cobro guardadas.";

        MessageBox.Show("Reglas de cobro guardadas.\n" +
                        "Los registros ya cerrados conservan el monto que se les cobró.",
                        "Administración", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    void AplicarHora_Click(object sender, EventArgs e)
    {
        desfase = dtpHora.Value - DateTime.Now;
        lblEstadoHora.Text = "Hora ajustada manualmente.";
        ActualizarHora();
        ActualizarMontosActivos();
        lblMensaje.Text = "Hora del sistema ajustada.";
    }

    void HoraReal_Click(object sender, EventArgs e)
    {
        desfase = TimeSpan.Zero;
        dtpHora.Value = DateTime.Now;
        lblEstadoHora.Text = "Usando la hora real del equipo.";
        ActualizarHora();
        ActualizarMontosActivos();
        lblMensaje.Text = "Se volvió a la hora real.";
    }

    void AbrirTicket_CheckedChanged(object sender, EventArgs e)
    {
        abrirTickets = chkAbrirTicket.Checked;

        if (abrirTickets)
        {
            BD.GuardarConfig("AbrirTickets", "1");
        }
        else
        {
            BD.GuardarConfig("AbrirTickets", "0");
        }
    }

    // Calcula el monto a cobrar segun las reglas: gracia y forma de cobro
    double CalcularMonto(DateTime entrada, DateTime salida, out string detalle)
    {
        double minutos = (salida - entrada).TotalMinutes * aceleracion;

        if (minutos < 0)
        {
            minutos = 0;
        }

        // Dentro de los minutos de gracia no se cobra
        if (gracia > 0 && minutos <= gracia)
        {
            detalle = "Tiempo de gracia (" + (int)gracia + " min)";
            return 0;
        }

        double monto;

        if (fraccion == "Quince")
        {
            int fracciones = (int)Math.Ceiling(minutos / 15);

            if (fracciones < 1)
            {
                fracciones = 1;
            }

            monto = fracciones * (tarifa / 4);
            detalle = fracciones + " x 15 min";
        }
        else
        {
            int horas = (int)Math.Ceiling(minutos / 60);

            if (horas < 1)
            {
                horas = 1;
            }

            monto = horas * tarifa;
            detalle = horas + " hora(s)";
        }

        return monto;
    }

    // Tiempo que cuenta para el cobro: el tiempo real por la velocidad del cobro
    // (con velocidad 15, 4 minutos reales equivalen a 1 hora de cobro)
    TimeSpan TiempoCobro(DateTime entrada, DateTime salida)
    {
        double minutos = (salida - entrada).TotalMinutes * aceleracion;

        if (minutos < 0)
        {
            minutos = 0;
        }

        return TimeSpan.FromMinutes(minutos);
    }

    // Texto como "2 h 15 min"
    string FormatoTiempo(TimeSpan tiempo)
    {
        if (tiempo < TimeSpan.Zero)
        {
            tiempo = TimeSpan.Zero;
        }

        return (int)tiempo.TotalHours + " h " + tiempo.Minutes + " min";
    }

    DateTime LeerHora(string texto)
    {
        return DateTime.ParseExact(texto, FORMATO, CultureInfo.InvariantCulture);
    }

    // ============================================================
    //  Menu principal: vehiculos dentro
    // ============================================================

    // Vuelve a leer de la base de datos los vehiculos que estan dentro
    void CargarActivos()
    {
        DataTable datos = BD.Tabla("SELECT Id, HoraEntrada FROM Registros WHERE HoraSalida IS NULL ORDER BY Id");

        tablaActivos = new DataTable();
        tablaActivos.Columns.Add("ID", typeof(int));
        tablaActivos.Columns.Add("Hora de entrada", typeof(string));
        tablaActivos.Columns.Add("Monto a cargar (RD$)", typeof(double));
        tablaActivos.Columns.Add("Tiempo a cobrar", typeof(string));

        foreach (DataRow fila in datos.Rows)
        {
            tablaActivos.Rows.Add(Convert.ToInt32(fila["Id"]), Convert.ToString(fila["HoraEntrada"]), 0.0, "");
        }

        dgvActivos.DataSource = tablaActivos;
        dgvActivos.Columns[2].DefaultCellStyle.Format = "N2";

        ActualizarMontosActivos();
        lblDentro.Text = "Vehículos dentro: " + tablaActivos.Rows.Count;
    }

    // Recalcula el monto y el tiempo de cada vehiculo, y marca en rojo los que pasan el limite
    void ActualizarMontosActivos()
    {
        if (tablaActivos == null)
        {
            return;
        }

        DateTime ahora = Ahora();

        foreach (DataRow fila in tablaActivos.Rows)
        {
            DateTime entrada = LeerHora(Convert.ToString(fila[1]));
            string detalle;

            fila[2] = CalcularMonto(entrada, ahora, out detalle);
            fila[3] = FormatoTiempo(TiempoCobro(entrada, ahora));
        }

        foreach (DataGridViewRow filaTabla in dgvActivos.Rows)
        {
            DateTime entrada = LeerHora(Convert.ToString(filaTabla.Cells[1].Value));
            bool excede = alertaHoras > 0 && TiempoCobro(entrada, ahora).TotalHours > alertaHoras;

            if (excede)
            {
                filaTabla.DefaultCellStyle.BackColor = Color.LightCoral;
            }
            else
            {
                filaTabla.DefaultCellStyle.BackColor = Color.White;
            }
        }
    }

    // Registrar entrada (manual). Tambien se ejecuta cuando el Arduino avisa ENTRADA
    void RegistrarEntrada_Click(object sender, EventArgs e)
    {
        EntradaDeVehiculo();
    }

    void EntradaDeVehiculo()
    {
        if (ContarLibres() == 0)
        {
            // No hay plazas: no se abre la barrera ni se genera ticket.
            // El Arduino muestra "NO HAY PLAZAS DISPONIBLES" en su pantalla.
            lblMensaje.Text = "No hay estacionamientos disponibles: no se registró la entrada ni se generó ticket.";
            Registrar("ENTRADA", "Rechazada: no hay plazas disponibles");
            return;
        }

        string horaEntrada = Ahora().ToString(FORMATO, CultureInfo.InvariantCulture);
        int id = BD.InsertarEntrada(horaEntrada);
        lblMensaje.Text = "Entrada registrada. ID del vehículo: " + id;

        CargarActivos();
        CargarHistorial();

        EnviarSerial("ABRIR");
        tmrBarrera.Stop();
        tmrBarrera.Start();      // a los 4 segundos se envia CERRAR

        GenerarTicketEntrada(id, horaEntrada);
    }

    // Registrar salida: calcula el monto, cierra el registro y genera el ticket
    void RegistrarSalida_Click(object sender, EventArgs e)
    {
        if (dgvActivos.CurrentRow == null)
        {
            MessageBox.Show("Seleccione un vehículo de la tabla.", "Salida",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int id = Convert.ToInt32(dgvActivos.CurrentRow.Cells[0].Value);
        DateTime entrada = LeerHora(Convert.ToString(dgvActivos.CurrentRow.Cells[1].Value));
        DateTime salida = Ahora();

        string detalle;
        double monto = CalcularMonto(entrada, salida, out detalle);

        BD.Ejecutar("UPDATE Registros SET HoraSalida = @p0, Monto = @p1 WHERE Id = @p2",
                    salida.ToString(FORMATO, CultureInfo.InvariantCulture), monto, id);

        CargarActivos();
        CargarHistorial();
        lblMensaje.Text = "Salida registrada. ID " + id + " - Monto: RD$" + monto.ToString("N2");

        GenerarTicketSalida(id, entrada, salida, monto, detalle);

        // A los 2 segundos se abre la barrera para que el vehiculo salga
        tmrSalida.Stop();
        tmrSalida.Start();

        MessageBox.Show("Vehículo ID " + id + "\nCobro: " + detalle +
                        "\nMonto a pagar: RD$" + monto.ToString("N2"),
                        "Salida registrada", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    // ============================================================
    //  Historial (consultar, filtrar, modificar, eliminar y exportar)
    // ============================================================

    // Condiciones SQL segun los filtros de fechas y de ID
    string FiltroHistorial()
    {
        string filtro = "";

        if (chkFechas.Checked)
        {
            string desde = dtpDesde.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string hasta = dtpHasta.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            filtro = " WHERE substr(HoraEntrada, 1, 10) BETWEEN '" + desde + "' AND '" + hasta + "'";
        }

        int idBuscado;
        if (int.TryParse(txtBuscarId.Text.Trim(), out idBuscado))
        {
            if (filtro == "")
            {
                filtro = " WHERE Id = " + idBuscado;
            }
            else
            {
                filtro = filtro + " AND Id = " + idBuscado;
            }
        }

        return filtro;
    }

    void CargarHistorial()
    {
        string sql = "SELECT Id AS \"ID\", Monto AS \"Monto cargado (RD$)\", " +
                     "HoraEntrada AS \"Hora de entrada\", HoraSalida AS \"Hora de salida\" " +
                     "FROM Registros" + FiltroHistorial() + " ORDER BY Id DESC";

        dgvHistorial.DataSource = BD.Tabla(sql);

        if (dgvHistorial.Columns.Count > 1)
        {
            dgvHistorial.Columns[1].DefaultCellStyle.Format = "N2";
        }

        double total = Convert.ToDouble(BD.Consultar("SELECT IFNULL(SUM(Monto), 0) FROM Registros" + FiltroHistorial()));
        lblTotal.Text = "Total recaudado (registros mostrados): RD$" + total.ToString("N2");

        ActualizarResumen();

        if (picGrafica != null)
        {
            DibujarGrafica();
        }
    }

    // Aplicar filtros (tambien se llama al marcar o desmarcar "Filtrar por fechas")
    void Filtrar_Click(object sender, EventArgs e)
    {
        if (chkFechas.Checked && dtpDesde.Value.Date > dtpHasta.Value.Date)
        {
            MessageBox.Show("La fecha \"Desde\" no puede ser posterior a la fecha \"Hasta\".", "Filtros",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        int idBuscado;
        if (txtBuscarId.Text.Trim() != "" && !int.TryParse(txtBuscarId.Text.Trim(), out idBuscado))
        {
            MessageBox.Show("El ID debe ser un número.", "Filtros",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        CargarHistorial();
    }

    void QuitarFiltros_Click(object sender, EventArgs e)
    {
        txtBuscarId.Clear();
        chkFechas.Checked = false;
        CargarHistorial();
    }

    // Resumen con los numeros clave del dia (segun la hora del sistema)
    void ActualizarResumen()
    {
        string hoy = Ahora().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        int entraron = Convert.ToInt32(BD.Consultar("SELECT COUNT(*) FROM Registros WHERE substr(HoraEntrada, 1, 10) = '" + hoy + "'"));
        int salieron = Convert.ToInt32(BD.Consultar("SELECT COUNT(*) FROM Registros WHERE substr(HoraSalida, 1, 10) = '" + hoy + "'"));
        int dentro = Convert.ToInt32(BD.Consultar("SELECT COUNT(*) FROM Registros WHERE HoraSalida IS NULL"));
        double total = Convert.ToDouble(BD.Consultar("SELECT IFNULL(SUM(Monto), 0) FROM Registros WHERE substr(HoraSalida, 1, 10) = '" + hoy + "'"));

        // Tiempo promedio de permanencia de los vehiculos que salieron hoy
        DataTable salidasHoy = BD.Tabla("SELECT HoraEntrada, HoraSalida FROM Registros WHERE substr(HoraSalida, 1, 10) = '" + hoy + "'");
        double totalMinutos = 0;

        foreach (DataRow fila in salidasHoy.Rows)
        {
            DateTime ent = LeerHora(Convert.ToString(fila["HoraEntrada"]));
            DateTime sal = LeerHora(Convert.ToString(fila["HoraSalida"]));
            totalMinutos = totalMinutos + TiempoCobro(ent, sal).TotalMinutes;
        }

        string promedio = "-";
        if (salidasHoy.Rows.Count > 0)
        {
            promedio = FormatoTiempo(TimeSpan.FromMinutes(totalMinutos / salidasHoy.Rows.Count));
        }

        lblResEntraron.Text = "Vehículos que entraron hoy: " + entraron;
        lblResSalieron.Text = "Vehículos atendidos hoy: " + salieron;
        lblResDentro.Text = "Vehículos dentro ahora: " + dentro;
        lblResLibres.Text = "Plazas libres: " + ContarLibres() + " de " + NUM_PLAZAS;
        lblResTotal.Text = "Total recaudado hoy: RD$" + total.ToString("N2");
        lblResTiempo.Text = "Tiempo promedio cobrado: " + promedio;
    }

    // ID del registro seleccionado en el historial (-1 si no hay ninguno)
    int IdSeleccionadoHistorial()
    {
        if (dgvHistorial.CurrentRow == null)
        {
            return -1;
        }
        return Convert.ToInt32(dgvHistorial.CurrentRow.Cells[0].Value);
    }

    // Al seleccionar una fila, sus horas se copian a los cuadros de texto (solo administrador)
    void Historial_SelectionChanged(object sender, EventArgs e)
    {
        if (dgvHistorial.CurrentRow == null)
        {
            txtEntrada.Text = "";
            txtSalida.Text = "";
            return;
        }

        txtEntrada.Text = Convert.ToString(dgvHistorial.CurrentRow.Cells[2].Value);
        txtSalida.Text = Convert.ToString(dgvHistorial.CurrentRow.Cells[3].Value);
    }

    // Modificar las horas del registro seleccionado (solo administrador)
    void Modificar_Click(object sender, EventArgs e)
    {
        int id = IdSeleccionadoHistorial();

        if (id < 0)
        {
            MessageBox.Show("Seleccione un registro de la tabla.", "Modificar",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        DateTime entrada;
        if (!DateTime.TryParseExact(txtEntrada.Text.Trim(), FORMATO, CultureInfo.InvariantCulture,
                                    DateTimeStyles.None, out entrada))
        {
            MessageBox.Show("La hora de entrada no tiene el formato correcto (aaaa-MM-dd HH:mm:ss).",
                            "Modificar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        object salidaBD = DBNull.Value;   // sin salida = vacio en la base de datos
        object montoBD = DBNull.Value;
        string textoSalida = txtSalida.Text.Trim();

        if (textoSalida != "")
        {
            DateTime salida;
            if (!DateTime.TryParseExact(textoSalida, FORMATO, CultureInfo.InvariantCulture,
                                        DateTimeStyles.None, out salida))
            {
                MessageBox.Show("La hora de salida no tiene el formato correcto (aaaa-MM-dd HH:mm:ss).",
                                "Modificar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (salida < entrada)
            {
                MessageBox.Show("La hora de salida no puede ser anterior a la de entrada.",
                                "Modificar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string detalle;
            salidaBD = salida.ToString(FORMATO, CultureInfo.InvariantCulture);
            montoBD = CalcularMonto(entrada, salida, out detalle);
        }

        BD.Ejecutar("UPDATE Registros SET HoraEntrada = @p0, HoraSalida = @p1, Monto = @p2 WHERE Id = @p3",
                    entrada.ToString(FORMATO, CultureInfo.InvariantCulture), salidaBD, montoBD, id);

        CargarActivos();
        CargarHistorial();
        lblMensaje.Text = "Registro " + id + " modificado.";
    }

    // Eliminar el registro seleccionado (solo administrador)
    void Eliminar_Click(object sender, EventArgs e)
    {
        int id = IdSeleccionadoHistorial();

        if (id < 0)
        {
            MessageBox.Show("Seleccione un registro de la tabla.", "Eliminar",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        DialogResult respuesta = MessageBox.Show("¿Eliminar el registro con ID " + id + "?", "Confirmar",
                                                 MessageBoxButtons.YesNo, MessageBoxIcon.Question);

        if (respuesta == DialogResult.Yes)
        {
            BD.Ejecutar("DELETE FROM Registros WHERE Id = @p0", id);
            CargarActivos();
            CargarHistorial();
            lblMensaje.Text = "Registro " + id + " eliminado.";
        }
    }

    // Exportar a CSV los registros que se muestran en el historial (solo administrador)
    void ExportarCsv_Click(object sender, EventArgs e)
    {
        DataTable tabla = dgvHistorial.DataSource as DataTable;

        if (tabla == null || tabla.Rows.Count == 0)
        {
            MessageBox.Show("No hay registros para exportar.", "Exportar",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        SaveFileDialog dialogo = new SaveFileDialog();
        dialogo.Filter = "Archivo CSV (*.csv)|*.csv";
        dialogo.FileName = "historial_" + DateTime.Now.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture) + ".csv";

        if (dialogo.ShowDialog() != DialogResult.OK)
        {
            return;
        }

        // Se usa el separador de listas de Windows, que es el que Excel espera
        string separador = CultureInfo.CurrentCulture.TextInfo.ListSeparator;
        StringBuilder csv = new StringBuilder();

        for (int c = 0; c < tabla.Columns.Count; c++)
        {
            if (c > 0)
            {
                csv.Append(separador);
            }
            csv.Append(tabla.Columns[c].ColumnName);
        }
        csv.AppendLine();

        foreach (DataRow fila in tabla.Rows)
        {
            for (int c = 0; c < tabla.Columns.Count; c++)
            {
                if (c > 0)
                {
                    csv.Append(separador);
                }

                object valor = fila[c];

                if (valor == DBNull.Value)
                {
                    csv.Append("");
                }
                else if (c == 1)
                {
                    csv.Append(Convert.ToDouble(valor).ToString("0.00", CultureInfo.CurrentCulture));
                }
                else
                {
                    csv.Append(Convert.ToString(valor));
                }
            }
            csv.AppendLine();
        }

        try
        {
            File.WriteAllText(dialogo.FileName, csv.ToString(), new UTF8Encoding(true));
            lblMensaje.Text = "Historial exportado: " + dialogo.FileName;
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo guardar el archivo: " + ex.Message, "Exportar",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // ============================================================
    //  Ticket en PDF (se genera automaticamente y se puede repetir)
    // ============================================================

    string CarpetaTickets()
    {
        string carpeta = Path.Combine(Application.StartupPath, "Tickets");
        Directory.CreateDirectory(carpeta);
        return carpeta;
    }

    void AbrirArchivo(string ruta)
    {
        try
        {
            System.Diagnostics.ProcessStartInfo info = new System.Diagnostics.ProcessStartInfo(ruta);
            info.UseShellExecute = true;
            System.Diagnostics.Process.Start(info);
        }
        catch (Exception)
        {
            // si no hay visor de PDF, el archivo igual queda guardado
        }
    }

    // Ticket de entrada: lleva el ID que el conductor presenta al salir
    void GenerarTicketEntrada(int id, string horaEntrada)
    {
        try
        {
            string ruta = Path.Combine(CarpetaTickets(), "ticket_entrada_" + id + "_" +
                          DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".pdf");

            string[] etiquetas = { "ID del vehículo:", "Hora de entrada:", "Atendido por:" };
            string[] valores = { id.ToString(), horaEntrada, usuarioActual };
            string[] pie = { "Conserve este ticket: el ID se", "presenta al momento de la salida." };

            CrearPdf(ruta, "Ticket de entrada", etiquetas, valores, "", "", pie);

            lblMensaje.Text = lblMensaje.Text + "  Ticket PDF generado.";

            if (abrirTickets)
            {
                AbrirArchivo(ruta);
            }
        }
        catch (Exception ex)
        {
            lblMensaje.Text = "No se pudo generar el ticket de entrada: " + ex.Message;
        }
    }

    // Ticket de salida: incluye el tiempo, el cobro y el monto a pagar
    void GenerarTicketSalida(int id, DateTime entrada, DateTime salida, double monto, string detalle)
    {
        try
        {
            string ruta = Path.Combine(CarpetaTickets(), "ticket_salida_" + id + "_" +
                          DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".pdf");

            string[] etiquetas;
            string[] valores;

            if (detalle != "")
            {
                etiquetas = new string[] { "ID del vehículo:", "Hora de entrada:", "Hora de salida:",
                                           "Tiempo cobrado:", "Cobro:", "Atendido por:" };
                valores = new string[] { id.ToString(),
                                         entrada.ToString(FORMATO, CultureInfo.InvariantCulture),
                                         salida.ToString(FORMATO, CultureInfo.InvariantCulture),
                                         FormatoTiempo(TiempoCobro(entrada, salida)), detalle, usuarioActual };
            }
            else
            {
                etiquetas = new string[] { "ID del vehículo:", "Hora de entrada:", "Hora de salida:",
                                           "Tiempo cobrado:", "Atendido por:" };
                valores = new string[] { id.ToString(),
                                         entrada.ToString(FORMATO, CultureInfo.InvariantCulture),
                                         salida.ToString(FORMATO, CultureInfo.InvariantCulture),
                                         FormatoTiempo(TiempoCobro(entrada, salida)), usuarioActual };
            }

            string[] pie = { "Gracias por su visita." };

            CrearPdf(ruta, "Ticket de salida", etiquetas, valores, "TOTAL A PAGAR:",
                     "RD$ " + monto.ToString("N2", CultureInfo.InvariantCulture), pie);

            lblMensaje.Text = lblMensaje.Text + "  Ticket PDF generado.";

            if (abrirTickets)
            {
                AbrirArchivo(ruta);
            }
        }
        catch (Exception ex)
        {
            lblMensaje.Text = "No se pudo generar el ticket de salida: " + ex.Message;
        }
    }

    // Boton "Ticket PDF del registro": vuelve a generar el ticket del registro seleccionado
    void TicketSeleccionado_Click(object sender, EventArgs e)
    {
        if (dgvHistorial.CurrentRow == null)
        {
            MessageBox.Show("Seleccione un registro de la tabla.", "Ticket",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int id = Convert.ToInt32(dgvHistorial.CurrentRow.Cells[0].Value);
        string textoEntrada = Convert.ToString(dgvHistorial.CurrentRow.Cells[2].Value);
        string textoSalida = Convert.ToString(dgvHistorial.CurrentRow.Cells[3].Value);

        if (textoSalida == "")
        {
            GenerarTicketEntrada(id, textoEntrada);
        }
        else
        {
            double monto = Convert.ToDouble(dgvHistorial.CurrentRow.Cells[1].Value);
            GenerarTicketSalida(id, LeerHora(textoEntrada), LeerHora(textoSalida), monto, "");
        }
    }

    // Escapa los caracteres especiales de un texto de PDF
    string EscaparPdf(string texto)
    {
        StringBuilder resultado = new StringBuilder();

        foreach (char c in texto)
        {
            if (c == '\\' || c == '(' || c == ')')
            {
                resultado.Append('\\');
                resultado.Append(c);
            }
            else if (c > 255)
            {
                resultado.Append('?');   // el PDF solo maneja caracteres hasta el 255
            }
            else
            {
                resultado.Append(c);
            }
        }

        return resultado.ToString();
    }

    string NumeroPdf(double valor)
    {
        return valor.ToString("0.##", CultureInfo.InvariantCulture);
    }

    // Instruccion de PDF que escribe un texto en la posicion (x, y)
    string PdfTexto(double x, double y, bool negrita, double tamano, string texto)
    {
        string fuente = "/F1";
        if (negrita)
        {
            fuente = "/F2";
        }

        return "BT " + fuente + " " + NumeroPdf(tamano) + " Tf " + NumeroPdf(x) + " " + NumeroPdf(y) +
               " Td (" + EscaparPdf(texto) + ") Tj ET\n";
    }

    // Instruccion de PDF que dibuja una linea horizontal
    string PdfLinea(double y)
    {
        return "0.5 w 15 " + NumeroPdf(y) + " m 265 " + NumeroPdf(y) + " l S\n";
    }

    // Arma el ticket (texto) y lo guarda como archivo PDF.
    // El PDF se escribe a mano, asi que no hace falta instalar ninguna libreria.
    void CrearPdf(string ruta, string subtitulo, string[] etiquetas, string[] valores,
                  string etiquetaTotal, string valorTotal, string[] pie)
    {
        StringBuilder c = new StringBuilder();
        double y = 310;

        c.Append(PdfTexto(15, y, true, 10.5, "ESTACIONAMIENTO INTELIGENTE"));
        y = y - 16;
        c.Append(PdfTexto(15, y, false, 9, subtitulo));
        y = y - 10;
        c.Append(PdfLinea(y));
        y = y - 20;

        for (int i = 0; i < etiquetas.Length; i++)
        {
            c.Append(PdfTexto(15, y, false, 9, etiquetas[i]));
            c.Append(PdfTexto(105, y, true, 9, valores[i]));
            y = y - 17;
        }

        if (valorTotal != "")
        {
            c.Append(PdfLinea(y + 8));
            y = y - 14;
            c.Append(PdfTexto(15, y, true, 10, etiquetaTotal));
            c.Append(PdfTexto(105, y, true, 14, valorTotal));
            y = y - 14;
        }

        c.Append(PdfLinea(y + 4));
        y = y - 14;

        foreach (string linea in pie)
        {
            c.Append(PdfTexto(15, y, false, 8, linea));
            y = y - 12;
        }

        EscribirPdf(ruta, c.ToString());
    }

    // Construye el archivo PDF. Todos los caracteres son de 1 byte (Latin-1),
    // por eso la posicion de cada objeto es simplemente la longitud del texto.
    void EscribirPdf(string ruta, string contenido)
    {
        StringBuilder pdf = new StringBuilder();
        int[] pos = new int[7];

        pdf.Append("%PDF-1.4\n");

        pos[1] = pdf.Length;
        pdf.Append("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

        pos[2] = pdf.Length;
        pdf.Append("2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n");

        pos[3] = pdf.Length;
        pdf.Append("3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 280 330] /Contents 4 0 R " +
                   "/Resources << /Font << /F1 5 0 R /F2 6 0 R >> >> >>\nendobj\n");

        pos[4] = pdf.Length;
        pdf.Append("4 0 obj\n<< /Length " + contenido.Length + " >>\nstream\n" + contenido + "endstream\nendobj\n");

        pos[5] = pdf.Length;
        pdf.Append("5 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>\nendobj\n");

        pos[6] = pdf.Length;
        pdf.Append("6 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>\nendobj\n");

        int inicioXref = pdf.Length;
        pdf.Append("xref\n0 7\n");
        pdf.Append("0000000000 65535 f \n");

        for (int i = 1; i <= 6; i++)
        {
            pdf.Append(pos[i].ToString("D10") + " 00000 n \n");
        }

        pdf.Append("trailer\n<< /Size 7 /Root 1 0 R >>\nstartxref\n" + inicioXref + "\n%%EOF\n");

        File.WriteAllBytes(ruta, Encoding.GetEncoding("ISO-8859-1").GetBytes(pdf.ToString()));
    }

    void CarpetaTickets_Click(object sender, EventArgs e)
    {
        AbrirArchivo(CarpetaTickets());
    }

    // ============================================================
    //  Respaldo de la base de datos
    // ============================================================

    void Respaldo_Click(object sender, EventArgs e)
    {
        SaveFileDialog dialogo = new SaveFileDialog();
        dialogo.Filter = "Base de datos SQLite (*.db)|*.db";
        dialogo.FileName = "estacionamiento_respaldo_" +
                           DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".db";

        if (dialogo.ShowDialog() != DialogResult.OK)
        {
            return;
        }

        try
        {
            File.Copy(BD.Ruta, dialogo.FileName, true);
            lblMensaje.Text = "Respaldo guardado: " + dialogo.FileName;
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo guardar el respaldo: " + ex.Message, "Respaldo",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // ============================================================
    //  Gestion de usuarios (solo administrador)
    // ============================================================

    // Muestra la lista de usuarios (sin contrasenas)
    void CargarUsuarios()
    {
        dgvUsuarios.DataSource = BD.Tabla("SELECT Usuario, Rol FROM Usuarios ORDER BY Rol, Usuario");
    }

    // Agrega un usuario nuevo con el rol elegido
    void AgregarUsuario_Click(object sender, EventArgs e)
    {
        string usuario = txtNuevoUsuario.Text.Trim();
        string clave = txtNuevaClave.Text;

        if (usuario == "")
        {
            MessageBox.Show("Escriba el nombre del usuario.", "Usuarios",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (clave.Length < 4)
        {
            MessageBox.Show("La contraseña debe tener al menos 4 caracteres.", "Usuarios",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        int existe = Convert.ToInt32(BD.Consultar("SELECT COUNT(*) FROM Usuarios WHERE Usuario = @p0 COLLATE NOCASE", usuario));

        if (existe > 0)
        {
            MessageBox.Show("Ya existe un usuario con ese nombre.", "Usuarios",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string rol = cmbRol.SelectedItem.ToString();

        BD.Ejecutar("INSERT INTO Usuarios (Usuario, Clave, Rol) VALUES (@p0, @p1, @p2)",
                    usuario, BD.Hash(clave), rol);

        txtNuevoUsuario.Clear();
        txtNuevaClave.Clear();
        cmbRol.SelectedIndex = 0;

        CargarUsuarios();
        lblMensaje.Text = "Usuario \"" + usuario + "\" agregado como " + rol + ".";
    }

    // Elimina el usuario seleccionado en la lista
    void EliminarUsuario_Click(object sender, EventArgs e)
    {
        if (dgvUsuarios.CurrentRow == null)
        {
            MessageBox.Show("Seleccione un usuario de la lista.", "Usuarios",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string usuario = Convert.ToString(dgvUsuarios.CurrentRow.Cells[0].Value);

        // Como quien elimina es administrador y no puede eliminarse a si mismo,
        // siempre queda al menos un administrador
        if (string.Equals(usuario, usuarioActual, StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("No puede eliminar el usuario con el que inició sesión.", "Usuarios",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        DialogResult respuesta = MessageBox.Show("¿Eliminar al usuario \"" + usuario + "\"?", "Confirmar",
                                                 MessageBoxButtons.YesNo, MessageBoxIcon.Question);

        if (respuesta == DialogResult.Yes)
        {
            BD.Ejecutar("DELETE FROM Usuarios WHERE Usuario = @p0", usuario);
            CargarUsuarios();
            lblMensaje.Text = "Usuario \"" + usuario + "\" eliminado.";
        }
    }

    // Cambia la contrasena del usuario seleccionado por la que se escribio arriba
    void CambiarClaveUsuario_Click(object sender, EventArgs e)
    {
        if (dgvUsuarios.CurrentRow == null)
        {
            MessageBox.Show("Seleccione un usuario de la lista.", "Usuarios",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (txtNuevaClave.Text.Length < 4)
        {
            MessageBox.Show("Escriba la contraseña nueva (mínimo 4 caracteres) en el cuadro \"Contraseña\".",
                            "Usuarios", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string usuario = Convert.ToString(dgvUsuarios.CurrentRow.Cells[0].Value);

        BD.Ejecutar("UPDATE Usuarios SET Clave = @p0 WHERE Usuario = @p1", BD.Hash(txtNuevaClave.Text), usuario);

        txtNuevaClave.Clear();
        lblMensaje.Text = "Contraseña de \"" + usuario + "\" cambiada.";
    }

    // Cambia el rol del usuario seleccionado por el que se eligio arriba
    void CambiarRol_Click(object sender, EventArgs e)
    {
        if (dgvUsuarios.CurrentRow == null)
        {
            MessageBox.Show("Seleccione un usuario de la lista.", "Usuarios",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string usuario = Convert.ToString(dgvUsuarios.CurrentRow.Cells[0].Value);
        string rolActual = Convert.ToString(dgvUsuarios.CurrentRow.Cells[1].Value);
        string rolNuevo = cmbRol.SelectedItem.ToString();

        if (rolActual == rolNuevo)
        {
            MessageBox.Show("Ese usuario ya tiene el rol " + rolNuevo + ".", "Usuarios",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (string.Equals(usuario, usuarioActual, StringComparison.OrdinalIgnoreCase) && rolNuevo != "Administrador")
        {
            MessageBox.Show("No puede quitarse el rol de administrador a sí mismo.", "Usuarios",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        BD.Ejecutar("UPDATE Usuarios SET Rol = @p0 WHERE Usuario = @p1", rolNuevo, usuario);

        CargarUsuarios();
        lblMensaje.Text = "El rol de \"" + usuario + "\" ahora es " + rolNuevo + ".";
    }

    void MiClave_Click(object sender, EventArgs e)
    {
        using (FormCambiarClave ventana = new FormCambiarClave(usuarioActual))
        {
            ventana.ShowDialog();
        }
    }

    // ============================================================
    //  Plazas
    // ============================================================

    int ContarLibres()
    {
        int libres = 0;

        for (int i = 0; i < NUM_PLAZAS; i++)
        {
            if (!ocupadas[i])
            {
                libres++;
            }
        }

        return libres;
    }

    // Pinta cada plaza de verde (libre) o rojo (ocupada), muestra la alerta de lleno
    // y actualiza la pantalla LCD del Arduino
    void RefrescarPlazas()
    {
        for (int i = 0; i < NUM_PLAZAS; i++)
        {
            if (ocupadas[i])
            {
                lblPlazas[i].BackColor = Color.IndianRed;
                lblPlazas[i].Text = "Plaza " + (i + 1) + "\nOCUPADA";
            }
            else
            {
                lblPlazas[i].BackColor = Color.LightGreen;
                lblPlazas[i].Text = "Plaza " + (i + 1) + "\nLIBRE";
            }
        }

        // Se sincronizan los botones de la pestana Maqueta (solo existen para el administrador)
        actualizandoPlazas = true;

        for (int i = 0; i < NUM_PLAZAS; i++)
        {
            if (chkPlazas[i] != null)
            {
                chkPlazas[i].Checked = ocupadas[i];

                if (ocupadas[i])
                {
                    chkPlazas[i].Text = "Plaza " + (i + 1) + "\nOCUPADA";
                }
                else
                {
                    chkPlazas[i].Text = "Plaza " + (i + 1) + "\nLIBRE";
                }
            }
        }

        actualizandoPlazas = false;

        int libres = ContarLibres();
        lblLibres.Text = "Plazas libres: " + libres + " de " + NUM_PLAZAS;
        lblLleno.Visible = (libres == 0);

        if (lblResLibres != null)
        {
            lblResLibres.Text = "Plazas libres: " + libres + " de " + NUM_PLAZAS;
        }

        // Solo se envia al Arduino cuando el numero de plazas libres cambia
        if (libres != ultimoLibres)
        {
            ultimoLibres = libres;
            EnviarSerial("LCD:Libres " + libres);
        }
    }

    // Interpreta un mensaje como "P1:1,P2:0,P3:0,P4:1"  (1 = ocupada, 0 = libre)
    void ActualizarPlazas(string linea)
    {
        string[] partes = linea.Split(',');

        foreach (string parte in partes)
        {
            string[] datos = parte.Split(':');

            if (datos.Length == 2 && datos[0].Length >= 2 && datos[0][0] == 'P')
            {
                int numero;
                if (int.TryParse(datos[0].Substring(1), out numero) && numero >= 1 && numero <= NUM_PLAZAS)
                {
                    ocupadas[numero - 1] = (datos[1].Trim() == "1");
                }
            }
        }

        RefrescarPlazas();
    }

    // Activa o desactiva el control manual de las plazas (pestana Maqueta)
    void Simulacion_CheckedChanged(object sender, EventArgs e)
    {
        simulacion = chkSimulacion.Checked;

        if (simulacion)
        {
            lblMensaje.Text = "Control manual de plazas activado: se ignoran los sensores y funciona el DIP switch.";
            EnviarSerial("MANUAL:1");
            Registrar("MANUAL", "Control manual de plazas activado");
        }
        else
        {
            lblMensaje.Text = "Control manual desactivado: las plazas vuelven a depender de los sensores.";
            EnviarSerial("MANUAL:0");
            Registrar("MANUAL", "Control manual de plazas desactivado");
        }
    }

    // Un clic en el boton de una plaza la cambia entre libre y ocupada
    void PlazaManual_CheckedChanged(object sender, EventArgs e)
    {
        if (actualizandoPlazas)
        {
            return;     // el cambio vino de un sensor, no de un clic
        }

        int indice = Array.IndexOf(chkPlazas, (CheckBox)sender);

        if (indice < 0)
        {
            return;
        }

        // Al usar los botones se activa el control manual para que los sensores no los cambien
        if (!chkSimulacion.Checked)
        {
            chkSimulacion.Checked = true;
        }

        ocupadas[indice] = chkPlazas[indice].Checked;

        if (ocupadas[indice])
        {
            Registrar("MANUAL", "Plaza " + (indice + 1) + " -> OCUPADA");
        }
        else
        {
            Registrar("MANUAL", "Plaza " + (indice + 1) + " -> LIBRE");
        }

        RefrescarPlazas();

        // El Arduino guarda el mismo estado para mostrarlo en su pantalla
        string estado = "PLAZAS:";
        for (int i = 0; i < NUM_PLAZAS; i++)
        {
            estado = estado + (ocupadas[i] ? "1" : "0");
        }
        EnviarSerial(estado);
    }

    // Simula que se presiono el boton fisico de entrada de la maqueta
    void SimularEntrada_Click(object sender, EventArgs e)
    {
        ProcesarLinea("ENTRADA");
    }

    // ============================================================
    //  Barrera manual
    // ============================================================

    void AbrirBarrera_Click(object sender, EventArgs e)
    {
        tmrBarrera.Stop();    // queda abierta hasta que se presione Cerrar
        EnviarSerial("ABRIR");
        lblMensaje.Text = "Barrera abierta manualmente.";
    }

    void CerrarBarrera_Click(object sender, EventArgs e)
    {
        tmrBarrera.Stop();
        EnviarSerial("CERRAR");
        lblMensaje.Text = "Barrera cerrada manualmente.";
    }

    // ============================================================
    //  Registro de eventos serial
    // ============================================================

    // Agrega una linea al registro (solo existe para el administrador)
    void Registrar(string direccion, string texto)
    {
        if (txtLog == null)
        {
            return;
        }

        string hora = Ahora().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        txtLog.AppendText(hora + "  " + direccion.PadRight(13) + texto + "\r\n");

        // Se conservan solo las ultimas 200 lineas
        if (txtLog.Lines.Length > 250)
        {
            string[] todas = txtLog.Lines;
            string[] ultimas = new string[200];
            Array.Copy(todas, todas.Length - 200, ultimas, 0, 200);
            txtLog.Lines = ultimas;
            txtLog.SelectionStart = txtLog.Text.Length;
            txtLog.ScrollToCaret();
        }
    }

    void LimpiarLog_Click(object sender, EventArgs e)
    {
        txtLog.Clear();
    }

    // ============================================================
    //  Grafica de ingresos por dia (dibujada con GDI+, sin librerias)
    // ============================================================

    void ActualizarGrafica_Click(object sender, EventArgs e)
    {
        DibujarGrafica();
    }

    void DibujarGrafica()
    {
        int ancho = picGrafica.Width - 4;
        int alto = picGrafica.Height - 4;

        Bitmap imagen = new Bitmap(ancho, alto);

        using (Graphics g = Graphics.FromImage(imagen))
        {
            g.Clear(Color.White);

            Font fuente = new Font("Segoe UI", 9);
            Font fuenteTitulo = new Font("Segoe UI", 11, FontStyle.Bold);

            g.DrawString("Ingresos por día (RD$) - últimos 7 días con movimiento", fuenteTitulo, Brushes.Black, 10, 5);

            // Los 7 dias mas recientes que tengan salidas, con su total cobrado
            DataTable datos = BD.Tabla("SELECT substr(HoraSalida, 1, 10) AS Dia, SUM(Monto) AS Total " +
                                       "FROM Registros WHERE HoraSalida IS NOT NULL " +
                                       "GROUP BY substr(HoraSalida, 1, 10) ORDER BY Dia DESC LIMIT 7");
            int cantidad = datos.Rows.Count;

            if (cantidad == 0)
            {
                g.DrawString("Todavía no hay ingresos registrados.", fuente, Brushes.Gray, 20, 50);
            }
            else
            {
                double maximo = 0;

                for (int i = 0; i < cantidad; i++)
                {
                    double valor = Convert.ToDouble(datos.Rows[i]["Total"]);
                    if (valor > maximo)
                    {
                        maximo = valor;
                    }
                }

                if (maximo <= 0)
                {
                    maximo = 1;
                }

                int margenIzq = 40;
                int margenInf = 40;
                int margenSup = 40;
                int areaAncho = ancho - margenIzq - 20;
                int areaAlto = alto - margenSup - margenInf;
                int base_y = margenSup + areaAlto;

                // Ejes
                g.DrawLine(Pens.Black, margenIzq, margenSup, margenIzq, base_y);
                g.DrawLine(Pens.Black, margenIzq, base_y, margenIzq + areaAncho, base_y);

                int espacio = areaAncho / 7;

                // Las filas vienen del mas reciente al mas antiguo: se dibujan al reves
                for (int k = 0; k < cantidad; k++)
                {
                    DataRow fila = datos.Rows[cantidad - 1 - k];
                    double valor = Convert.ToDouble(fila["Total"]);
                    string dia = Convert.ToString(fila["Dia"]);

                    int alturaBarra = (int)(valor / maximo * (areaAlto - 25));
                    int x = margenIzq + k * espacio + espacio / 6;
                    int y = base_y - alturaBarra;

                    using (SolidBrush pincelBarra = new SolidBrush(colorBarra))
                    using (Pen bordeBarra = new Pen(colorBotonBorde, 1))
                    {
                        g.FillRectangle(pincelBarra, x, y, espacio * 2 / 3, alturaBarra);
                        g.DrawRectangle(bordeBarra, x, y, espacio * 2 / 3, alturaBarra);
                    }
                    g.DrawString(valor.ToString("N0"), fuente, Brushes.Black, x, y - 18);
                    g.DrawString(dia.Substring(5), fuente, Brushes.Black, x, base_y + 6);
                }
            }
        }

        Image anterior = picGrafica.Image;
        picGrafica.Image = imagen;

        if (anterior != null)
        {
            anterior.Dispose();
        }
    }

    // ============================================================
    //  Comunicacion serial con el Arduino Nano
    // ============================================================

    void CargarPuertos()
    {
        cmbPuertos.Items.Clear();
        cmbPuertos.Items.AddRange(SerialPort.GetPortNames());

        if (cmbPuertos.Items.Count > 0)
        {
            cmbPuertos.SelectedIndex = 0;
        }
    }

    // Vuelve a buscar los puertos cada vez que se abre la lista
    void Puertos_DropDown(object sender, EventArgs e)
    {
        string seleccionado = Convert.ToString(cmbPuertos.SelectedItem);
        CargarPuertos();

        if (seleccionado != "" && cmbPuertos.Items.Contains(seleccionado))
        {
            cmbPuertos.SelectedItem = seleccionado;
        }
    }

    void Conectar_Click(object sender, EventArgs e)
    {
        if (puerto.IsOpen)
        {
            puerto.Close();
            btnConectar.Text = "Conectar";
            lblCom.Text = "Desconectado";
            lblCom.ForeColor = Color.FromArgb(180, 0, 0);
            Registrar("CONEXION", "Puerto cerrado");
            return;
        }

        if (cmbPuertos.SelectedItem == null)
        {
            MessageBox.Show("No hay ningún puerto COM disponible. Conecte el Arduino Nano.",
                            "Conexión", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            puerto.PortName = cmbPuertos.SelectedItem.ToString();
            puerto.Open();

            bufferSerial = "";
            ultimoLibres = -1;     // para que se vuelva a enviar el estado a la LCD

            btnConectar.Text = "Desconectar";
            lblCom.Text = "Conectado a " + puerto.PortName;
            lblCom.ForeColor = Color.Green;
            Registrar("CONEXION", "Puerto " + puerto.PortName + " abierto");

            // Si el control manual ya estaba activado, se le avisa al Arduino
            if (simulacion)
            {
                string estado = "PLAZAS:";
                for (int i = 0; i < NUM_PLAZAS; i++)
                {
                    estado = estado + (ocupadas[i] ? "1" : "0");
                }
                EnviarSerial("MANUAL:1");
                EnviarSerial(estado);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo abrir el puerto: " + ex.Message,
                            "Conexión", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // Este evento ocurre en otro hilo: solo se lee el texto y se pasa al hilo de la ventana
    void Puerto_DataReceived(object sender, SerialDataReceivedEventArgs e)
    {
        try
        {
            string datos = puerto.ReadExisting();
            BeginInvoke(new Action(delegate { AgregarDatos(datos); }));
        }
        catch (Exception)
        {
            // el puerto se cerro o la ventana se esta cerrando
        }
    }

    // Junta los pedazos de texto recibidos y procesa cada linea completa
    void AgregarDatos(string datos)
    {
        bufferSerial = bufferSerial + datos;

        int posicion = bufferSerial.IndexOf('\n');

        while (posicion >= 0)
        {
            string linea = bufferSerial.Substring(0, posicion).Trim();
            bufferSerial = bufferSerial.Substring(posicion + 1);

            if (linea != "")
            {
                ProcesarLinea(linea);
            }

            posicion = bufferSerial.IndexOf('\n');
        }
    }

    void ProcesarLinea(string linea)
    {
        bool esLectura = linea.StartsWith("P");

        // Las lecturas de plazas llegan muy seguido: solo se muestran si se pidio
        if (!esLectura || (chkLecturas != null && chkLecturas.Checked))
        {
            Registrar("RECIBIDO", linea);
        }

        if (linea == "ENTRADA")
        {
            EntradaDeVehiculo();
        }
        else if (linea.StartsWith("DIP:"))
        {
            // Los interruptores del DIP solo cuentan con el control manual activado
            if (simulacion)
            {
                string[] valores = linea.Substring(4).Split(',');

                for (int i = 0; i < NUM_PLAZAS && i < valores.Length; i++)
                {
                    ocupadas[i] = (valores[i].Trim() == "1");
                }

                Registrar("MANUAL", "DIP switch: plazas actualizadas");
                RefrescarPlazas();
            }
        }
        else if (esLectura)
        {
            if (!simulacion)    // con el control manual de plazas se ignoran los sensores
            {
                ActualizarPlazas(linea);
            }
        }
    }

    void EnviarSerial(string texto)
    {
        if (puerto.IsOpen)
        {
            try
            {
                puerto.WriteLine(texto);
                Registrar("ENVIADO", texto);
            }
            catch (Exception ex)
            {
                lblMensaje.Text = "Error al enviar por el puerto serial: " + ex.Message;
            }
        }
        else
        {
            Registrar("SIN CONEXION", texto);    // el mensaje no se envio
        }
    }

    // Pasados 2 segundos desde que se registro la salida, se abre la barrera
    // (despues se cierra sola a los 4 segundos, con el mismo temporizador de la entrada)
    void Salida_Tick(object sender, EventArgs e)
    {
        tmrSalida.Stop();
        EnviarSerial("ABRIR");
        tmrBarrera.Stop();
        tmrBarrera.Start();
    }

    // Pasados 4 segundos desde que se abrio, se cierra la barrera
    void Barrera_Tick(object sender, EventArgs e)
    {
        tmrBarrera.Stop();
        EnviarSerial("CERRAR");
    }

    // ============================================================
    //  Cierre de sesion y de la ventana
    // ============================================================

    void CerrarSesion_Click(object sender, EventArgs e)
    {
        CerrarSesion = true;   // al cerrar esta ventana, Main vuelve a mostrar el login
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        tmrReloj.Stop();
        tmrBarrera.Stop();
        tmrSalida.Stop();

        if (puerto.IsOpen)
        {
            puerto.Close();
        }

        base.OnFormClosing(e);
    }

    // ============================================================
    //  Punto de entrada
    // ============================================================

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        try
        {
            BD.Inicializar();
        }
        catch (Exception ex)
        {
            MessageBox.Show("No se pudo abrir la base de datos:\n" + ex.Message,
                            "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        do
        {
            CerrarSesion = false;
            string usuario;
            string rol;

            using (FormLogin login = new FormLogin())
            {
                if (login.ShowDialog() != DialogResult.OK)
                {
                    return;   // el usuario presiono Salir
                }

                usuario = login.Usuario;
                rol = login.Rol;
            }

            Application.Run(new Estacionamiento(usuario, rol == "Administrador"));

        } while (CerrarSesion);
    }
}