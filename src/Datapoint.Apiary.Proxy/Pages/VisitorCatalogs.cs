using System.Collections.Frozen;

namespace Datapoint.Apiary.Proxy.Pages;

public static class VisitorCatalogs
{
    public static readonly FrozenDictionary<string, string> Portuguese = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Not found"] = "Não encontrado",
        ["There's nothing here"] = "Não há nada aqui",
        ["No site is set up at this address. If you expected one, check the address, or contact whoever runs it."] =
            "Não há nenhum site configurado neste endereço. Se esperava um, verifique o endereço ou contacte quem o gere.",
        ["Starting"] = "A iniciar",
        ["This server is starting"] = "Este servidor está a iniciar",
        ["It isn't ready to serve this site yet. Try again in a minute."] = "Ainda não está pronto para servir este site. Tente novamente daqui a um minuto.",
        ["Unavailable"] = "Indisponível",
        ["This site is unavailable"] = "Este site está indisponível",
        ["It's turned off for now. If you expected it to work, contact whoever runs it."] =
            "Está desligado por agora. Se esperava que funcionasse, contacte quem o gere.",
        ["Not allowed"] = "Não permitido",
        ["You can't open this site from here"] = "Não pode abrir este site a partir daqui",
        ["It only accepts visitors from certain networks. If you need it, contact whoever runs it."] =
            "Só aceita visitantes de certas redes. Se precisar dele, contacte quem o gere.",
        ["Too many requests"] = "Demasiados pedidos",
        ["This site got too many requests from your network. Wait a moment, then try again."] =
            "Este site recebeu demasiados pedidos da sua rede. Aguarde um momento e tente novamente.",
        ["Blocked"] = "Bloqueado",
        ["This request was blocked"] = "Este pedido foi bloqueado",
        ["It looked like an attack on this site. If you think it shouldn't have been blocked, contact whoever runs it and quote this reference:"] =
            "Parecia um ataque a este site. Se acha que não devia ter sido bloqueado, contacte quem o gere e indique esta referência:",
        ["Your network is blocked for a while"] = "A sua rede está bloqueada durante algum tempo",
        ["Too many suspicious requests came from it. Try again later. If you think this is a mistake, contact whoever runs this site."] =
            "Chegaram dela demasiados pedidos suspeitos. Tente novamente mais tarde. Se acha que é um engano, contacte quem gere este site.",
        ["Checking your browser"] = "A verificar o seu navegador",
        ["This site is getting a lot of automated traffic, so your browser shows it isn't a bot first. It takes a few seconds and happens once a day."] =
            "Este site está a receber muito tráfego automático, por isso o seu navegador mostra primeiro que não é um robô. Demora alguns segundos e acontece uma vez por dia.",
        ["Wait a few seconds, then continue."] = "Aguarde alguns segundos e continue.",
        ["Something went wrong"] = "Algo correu mal",
        ["This site couldn't answer the request. Try again in a moment."] = "Este site não conseguiu responder ao pedido. Tente novamente daqui a pouco.",
        ["Maintenance"] = "Manutenção",
        ["Down for maintenance"] = "Em manutenção",
        ["This site is being worked on. Try again after {0} UTC."] = "Este site está em manutenção. Tente novamente depois de {0} UTC.",
        ["Not ready"] = "Ainda não está pronto",
        ["This site needs a secure connection"] = "Este site precisa de uma ligação segura",
        ["It asks for a password, which is only sent over HTTPS, and HTTPS isn't ready for this address yet. Try again in a few minutes."] =
            "Pede uma palavra-passe, que só é enviada por HTTPS, e o HTTPS ainda não está pronto para este endereço. Tente novamente daqui a alguns minutos.",
        ["Password"] = "Palavra-passe",
        ["Restricted access"] = "Acesso restrito",
        ["Enter the password you were given."] = "Introduza a palavra-passe que lhe deram.",
        ["This sign-in link no longer works. Enter the password, or ask whoever sent it for a new link."] =
            "Esta ligação de acesso já não funciona. Introduza a palavra-passe, ou peça uma nova ligação a quem a enviou.",
        ["Enter the password."] = "Introduza a palavra-passe.",
        ["That password isn't right. Check it, or ask whoever sent you the link."] =
            "Essa palavra-passe não está correta. Verifique-a, ou peça-a a quem lhe enviou a ligação.",
        ["Too many tries from your network. Wait 5 minutes, then try again."] =
            "Demasiadas tentativas a partir da sua rede. Aguarde 5 minutos e tente novamente.",
        ["Continue"] = "Continuar",
        ["No password? Ask whoever sent you the link."] = "Não tem a palavra-passe? Peça-a a quem lhe enviou a ligação.",
        ["Someone shared this site with you."] = "Alguém partilhou este site consigo.",
        ["You stay signed in on this browser for 1 day."] = "Mantém a sessão neste navegador durante 1 dia.",
        ["You stay signed in on this browser for {0} days."] = "Mantém a sessão neste navegador durante {0} dias.",
        ["Powered by Apiary"] = "Com tecnologia Apiary",
        ["Sign in"] = "Iniciar sessão",
        ["Sign in to continue"] = "Inicie sessão para continuar",
        ["This site is only for people who sign in. Open it in a browser to sign in."] =
            "Este site é só para quem inicia sessão. Abra-o num navegador para iniciar sessão.",
        ["Signing in isn't available"] = "Não é possível iniciar sessão",
        ["This site asks visitors to sign in, and signing in isn't ready yet. Try again later, or contact whoever runs it."] =
            "Este site pede aos visitantes que iniciem sessão, e o início de sessão ainda não está pronto. Tente novamente mais tarde, ou contacte quem o gere.",
        ["Signing in didn't work"] = "Não foi possível iniciar sessão",
        ["Open the site again to sign in. If it keeps happening, contact whoever runs it."] =
            "Abra o site novamente para iniciar sessão. Se continuar a acontecer, contacte quem o gere.",
        ["Your account can't open this site"] = "A sua conta não pode abrir este site",
        ["You signed in as {0}, which isn't allowed here. If you need it, contact whoever runs it."] =
            "Iniciou sessão como {0}, que não é permitido aqui. Se precisar dele, contacte quem o gere.",
        ["This site needs a certificate"] = "Este site precisa de um certificado",
        ["It only accepts devices with a certificate from whoever runs it. If you need it, contact them."] =
            "Só aceita dispositivos com um certificado de quem o gere. Se precisar dele, contacte-os.",
    }.ToFrozenDictionary(StringComparer.Ordinal);
}
